using AutoMapper;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Musync.Application.Contracts.Persistance;
using Musync.Application.Contracts.Services;
using Musync.Domain;

namespace Musync.Application.Features.Post.Queries.GetForYouFeed
{
    public sealed class GetForYouFeedQueryHandler : IRequestHandler<GetForYouFeedQuery, List<PostDTO>>
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUserService;
        private readonly IPostRepository _postRepository;
        private readonly IPostLikeRepository _postLikeRepository;
        private readonly ICommentRepository _commentRepository;
        private readonly IMapper _mapper;

        public GetForYouFeedQueryHandler(
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUserService,
            IPostRepository postRepository,
            IPostLikeRepository postLikeRepository,
            ICommentRepository commentRepository,
            IMapper mapper)
        {
            _userManager = userManager;
            _currentUserService = currentUserService;
            _postRepository = postRepository;
            _postLikeRepository = postLikeRepository;
            _commentRepository = commentRepository;
            _mapper = mapper;
        }

        public async Task<List<PostDTO>> Handle(GetForYouFeedQuery request, CancellationToken cancellationToken)
        {
            int currentUserId = _currentUserService.CurrentUserId;

            // Read fresh on every request, so changing favorite genres shows on the next refresh.
            List<int> myGenreIds = await _userManager.Users
                .Where(u => u.Id == currentUserId)
                .SelectMany(u => u.FavoriteGenres!.Select(g => g.Id))
                .ToListAsync(cancellationToken);

            List<Domain.Post> posts = await _postRepository.GetForYouAsync(currentUserId, myGenreIds, request.PageNumber, request.PageSize);
            HashSet<int> likedPostIds = await _postLikeRepository.GetLikedPostIdsAsync(currentUserId, posts.Select(post => post.Id));
            Dictionary<int, int> commentsCountByPostId = await _commentRepository.GetCommentsCountsAsync(posts.Select(post => post.Id));

            List<PostDTO> postDTOs = _mapper.Map<List<PostDTO>>(posts);
            foreach (PostDTO postDTO in postDTOs)
            {
                postDTO.Liked = likedPostIds.Contains(postDTO.Id);
                postDTO.CommentsCount = commentsCountByPostId.GetValueOrDefault(postDTO.Id);
            }

            return postDTOs;
        }
    }
}
