using Musync.Application.DTOs;
using Musync.Application.Features.Genre.Queries;

namespace Musync.Application.Features.Post
{
    public sealed record PostDTO
    {
        public int Id { get; set; }
        public int AuthorId { get; set; }
        public required UserDTO Author { get; set; }
        public string Caption { get; set; } = string.Empty;
        public required string Image { get; set; }
        // Mapped by AutoMapper through GenreProfile. Empty for posts created before genres existed.
        public List<GenreDTO> Genres { get; set; } = [];
        public bool Liked { get; set; } = false;
        public int CommentsCount { get; set; } = 0;
        public DateTimeOffset CreatedAt { get; set; }
    }
}
