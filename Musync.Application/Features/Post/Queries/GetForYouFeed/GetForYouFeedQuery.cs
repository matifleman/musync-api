using MediatR;

namespace Musync.Application.Features.Post.Queries.GetForYouFeed
{
    public sealed record GetForYouFeedQuery(int PageNumber = 1, int PageSize = 20) : IRequest<List<PostDTO>>;
}
