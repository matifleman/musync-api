using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Musync.Domain;
using Musync.Persistance.DatabaseContext;

namespace Musync.Persistance.Seeding
{
    /// <summary>
    /// Loads the demo dataset (users, follows, bands, releases, posts, likes and comments) from
    /// SeedData/demo-data.json into an empty database, copying its images into wwwroot.
    /// Runs only when the database has no users, so it never touches real data.
    /// </summary>
    public static class DemoDataSeeder
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        public static async Task SeedAsync(IServiceProvider services, string seedDirectory, string webRootPath, ILogger logger)
        {
            MusyncDbContext db = services.GetRequiredService<MusyncDbContext>();
            if (await db.Users.AnyAsync())
                return;

            string dataFile = Path.Combine(seedDirectory, "demo-data.json");
            if (!File.Exists(dataFile))
            {
                logger.LogWarning("Demo data file not found at {DataFile}; skipping seed.", dataFile);
                return;
            }

            SeedFile data = JsonSerializer.Deserialize<SeedFile>(await File.ReadAllTextAsync(dataFile), JsonOptions)
                ?? throw new InvalidOperationException("demo-data.json is empty.");

            // One transaction for the whole dataset: a failure leaves the database empty (and
            // seedable on the next start) instead of half-filled, and the API still starts.
            await using var transaction = await db.Database.BeginTransactionAsync();
            try
            {
                await SeedDataAsync(services, db, data, seedDirectory, webRootPath);
                await transaction.CommitAsync();
                logger.LogInformation("Seeded demo data: {Users} users, {Bands} bands, {Posts} posts.",
                    data.Users.Count, data.Bands.Count, data.Posts.Count);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                db.ChangeTracker.Clear();
                logger.LogError(ex, "Demo data seed failed; the database was left empty.");
            }
        }

        private static async Task SeedDataAsync(IServiceProvider services, MusyncDbContext db, SeedFile data, string seedDirectory, string webRootPath)
        {
            UserManager<ApplicationUser> userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            Dictionary<int, Genre> genres = await db.Genres.ToDictionaryAsync(g => g.Id);
            Dictionary<int, Instrument> instruments = await db.Instruments.ToDictionaryAsync(i => i.Id);
            DateTimeOffset now = DateTimeOffset.UtcNow;

            string CopyImage(string relativePath, string folder, string urlPrefix)
            {
                string fileName = $"seed-{Path.GetFileName(relativePath)}";
                string targetDirectory = Path.Combine(webRootPath, folder);
                Directory.CreateDirectory(targetDirectory);
                File.Copy(Path.Combine(seedDirectory, "images", relativePath), Path.Combine(targetDirectory, fileName), overwrite: true);
                return $"{urlPrefix}{folder}/{fileName}";
            }

            // Users. UserManager hashes the password exactly like a normal sign-up.
            Dictionary<string, ApplicationUser> users = [];
            foreach (SeedUser seedUser in data.Users)
            {
                ApplicationUser user = new()
                {
                    UserName = seedUser.UserName,
                    Email = seedUser.Email,
                    FirstName = seedUser.FirstName,
                    LastName = seedUser.LastName,
                    BornDate = DateOnly.Parse(seedUser.BornDate),
                    Bio = seedUser.Bio,
                    ProfilePicture = CopyImage(seedUser.Picture, "profile-pictures", ""),
                    OnboardingCompleted = true,
                    FavoriteGenres = seedUser.GenreIds.Select(id => genres[id]).ToList(),
                    FavoriteInstruments = seedUser.InstrumentIds.Select(id => instruments[id]).ToList(),
                };

                IdentityResult result = await userManager.CreateAsync(user, data.Password);
                if (!result.Succeeded)
                    throw new InvalidOperationException($"Could not seed user {seedUser.UserName}: " +
                        string.Join(", ", result.Errors.Select(e => e.Description)));

                users[seedUser.UserName] = user;
            }

            foreach (SeedUser seedUser in data.Users)
                foreach (string followed in seedUser.Follows)
                    users[seedUser.UserName].Followed!.Add(users[followed]);
            await db.SaveChangesAsync();

            // Bands. CreatedById is what makes the creator the band's manager; the context's
            // audit hook stamps 0 on insert outside a request, so it is set after the first save.
            foreach (SeedBand seedBand in data.Bands)
            {
                Band band = new()
                {
                    Name = seedBand.Name,
                    ProfilePicture = CopyImage(seedBand.Picture, "band-pictures", ""),
                    Genres = seedBand.GenreIds.Select(id => genres[id]).ToList(),
                    RequiredInstruments = seedBand.RequiredInstrumentIds.Select(id => instruments[id]).ToList(),
                };
                db.Bands.Add(band);
                await db.SaveChangesAsync();
                band.CreatedById = users[seedBand.Creator].Id;

                foreach (SeedBandMember member in seedBand.Members)
                    db.BandMembers.Add(new BandMember { BandId = band.Id, UserId = users[member.User].Id, InstrumentId = member.InstrumentId });

                foreach (string follower in seedBand.Followers)
                    db.BandFollowers.Add(new BandFollower { BandId = band.Id, UserId = users[follower].Id });

                foreach (SeedRelease seedRelease in seedBand.Releases)
                {
                    db.Releases.Add(new Release
                    {
                        BandId = band.Id,
                        Title = seedRelease.Title,
                        Type = Enum.Parse<ReleaseType>(seedRelease.Type),
                        Cover = CopyImage(seedRelease.Cover, "release-covers", ""),
                        Songs = seedRelease.Songs.Select((title, index) => new Song { ReleaseId = 0, Title = title, TrackNumber = index + 1 }).ToList(),
                    });
                }
                await db.SaveChangesAsync();
            }

            // Posts, oldest first: the feeds order by Id, so insertion order must match time.
            foreach (SeedPost seedPost in data.Posts.OrderByDescending(p => p.HoursAgo))
            {
                ApplicationUser author = users[seedPost.Author];
                Post post = new()
                {
                    AuthorId = author.Id,
                    Caption = seedPost.Caption,
                    Image = CopyImage(seedPost.Image, "images", "/"),
                    Genres = seedPost.GenreIds.Select(id => genres[id]).ToList(),
                    Likes = seedPost.Likes.Select(liker => new PostLike { UserId = users[liker].Id }).ToList(),
                };
                db.Posts.Add(post);
                await db.SaveChangesAsync();

                List<Comment> comments = seedPost.Comments
                    .Select(c => new Comment { PostId = post.Id, AuthorId = users[c[0]].Id, Text = c[1] })
                    .ToList();
                db.Comments.AddRange(comments);
                await db.SaveChangesAsync();

                // Backdate after insert: the audit hook only stamps CreatedAt on Added entries.
                DateTimeOffset postedAt = now.AddHours(-seedPost.HoursAgo);
                post.CreatedAt = postedAt;
                post.CreatedById = author.Id;
                for (int i = 0; i < comments.Count; i++)
                {
                    comments[i].CreatedAt = postedAt.AddMinutes(20 * (i + 1));
                    comments[i].CreatedById = comments[i].AuthorId;
                }
                await db.SaveChangesAsync();
            }

        }

        private sealed record SeedFile(string Password, List<SeedUser> Users, List<SeedBand> Bands, List<SeedPost> Posts);

        private sealed record SeedUser(
            string UserName, string Email, string FirstName, string LastName, string BornDate, string Picture,
            string? Bio, List<int> InstrumentIds, List<int> GenreIds, List<string> Follows);

        private sealed record SeedBand(
            string Name, string Creator, string Picture, List<int> GenreIds, List<int> RequiredInstrumentIds,
            List<SeedBandMember> Members, List<string> Followers, List<SeedRelease> Releases);

        private sealed record SeedBandMember(string User, int InstrumentId);

        private sealed record SeedRelease(string Title, string Type, string Cover, List<string> Songs);

        private sealed record SeedPost(
            string Author, string Image, int HoursAgo, List<int> GenreIds, string? Caption,
            List<string> Likes, List<List<string>> Comments);
    }
}
