using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Musync.Domain;

namespace Musync.Persistance.Configurations
{
    internal sealed class PostConfiguration : IEntityTypeConfiguration<Post>
    {
        public void Configure(EntityTypeBuilder<Post> builder)
        {
            builder.HasKey(p => p.Id);

            builder.Property(p => p.Caption)
                .HasMaxLength(Post.CaptionMaxLength);

            builder.HasOne(p => p.Author)
                .WithMany()
                .HasForeignKey(p => p.AuthorId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            // Unidirectional skip navigation, same shape as BandConfiguration's BandInstrument:
            // Genre doesn't need a Posts collection. Join rows cascade with either side.
            builder.HasMany(p => p.Genres)
                .WithMany()
                .UsingEntity(
                    "PostGenre",
                    r => r.HasOne(typeof(Genre)).WithMany().HasForeignKey("GenreId"),
                    l => l.HasOne(typeof(Post)).WithMany().HasForeignKey("PostId"));
        }
    }
}
