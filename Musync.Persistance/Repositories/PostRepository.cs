using Microsoft.EntityFrameworkCore;
using Musync.Application.Contracts.Persistance;
using Musync.Domain;
using Musync.Persistance.DatabaseContext;

namespace Musync.Persistance.Repositories
{
    public sealed class PostRepository : GenericRepository<Post>, IPostRepository
    {
        private readonly MusyncDbContext _dbContext;

        public PostRepository(MusyncDbContext dbContext) : base(dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<List<Post>> GetPostsByAuthorIdAsync(int authorId)
        {
            List<Post> userPosts = await _dbContext.Posts
                .Where(post => post.AuthorId == authorId)
                .Include(post => post.Genres)
                .ToListAsync();

            return userPosts;
        }

        // Read-only: the inherited GetByIdAsync doesn't Include the author, but PostDTO.Author
        // is required. AsNoTracking also guarantees a fresh instance rather than whatever the
        // identity map already holds, which matters when a handler re-reads a post it just wrote.
        public Task<Post?> GetPostWithAuthorAsync(int postId)
        {
            return _dbContext.Posts
                .AsNoTracking()
                .Include(post => post.Author)
                .Include(post => post.Genres)
                .FirstOrDefaultAsync(post => post.Id == postId);
        }

        // Tracked, and without the author on purpose: the caller replaces Genres and saves,
        // and an Included ApplicationUser would be rewritten along with it.
        public Task<Post?> GetPostWithGenresAsync(int postId)
        {
            return _dbContext.Posts
                .Include(post => post.Genres)
                .FirstOrDefaultAsync(post => post.Id == postId);
        }

        public Task<List<Post>> GetFeedAsync(int userId, int pageNumber, int pageSize)
        {
            // Own posts plus posts by users the caller follows. Ordered by Id because
            // SQLite can't translate ORDER BY on DateTimeOffset; Id follows insertion order.
            return _dbContext.Posts
                .Where(post => post.AuthorId == userId || post.Author!.Followers!.Any(follower => follower.Id == userId))
                .Include(post => post.Author)
                .Include(post => post.Genres)
                .OrderByDescending(post => post.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }
    
        public Task<List<Post>> GetForYouAsync(int userId, IReadOnlyCollection<int> genreIds, int pageNumber, int pageSize)
        {
            // Same ranking idea as the Discover suggestions: posts sharing more genres with the
            // caller's favorites come first, newest first within a tie. Posts with no match are
            // kept at the end, so a caller with no favorite genres gets the latest posts from
            // this same query instead of a separate fallback.
            return _dbContext.Posts
                .Where(post => post.AuthorId != userId)
                .Include(post => post.Author)
                .Include(post => post.Genres)
                .OrderByDescending(post => post.Genres.Count(genre => genreIds.Contains(genre.Id)))
                .ThenByDescending(post => post.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();
        }
}
}
