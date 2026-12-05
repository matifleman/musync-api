using MediatR;

namespace Musync.Application.Features.Post.Commands.UpdatePostGenres
{
    public sealed record UpdatePostGenresCommand(int PostId, List<int> GenreIds) : IRequest<PostDTO>;
}
