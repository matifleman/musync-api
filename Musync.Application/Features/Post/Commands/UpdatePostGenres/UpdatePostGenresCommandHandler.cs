using AutoMapper;
using FluentValidation.Results;
using MediatR;
using Musync.Application.Contracts.Persistance;
using Musync.Application.Contracts.Services;
using Musync.Application.Exceptions;

namespace Musync.Application.Features.Post.Commands.UpdatePostGenres
{
    public sealed class UpdatePostGenresCommandHandler : IRequestHandler<UpdatePostGenresCommand, PostDTO>
    {
        private readonly ICurrentUserService _currentUserService;
        private readonly IPostRepository _postRepository;
        private readonly IGenreRepository _genreRepository;
        private readonly IPostLikeRepository _postLikeRepository;
        private readonly ICommentRepository _commentRepository;
        private readonly IMapper _mapper;

        public UpdatePostGenresCommandHandler(
            ICurrentUserService currentUserService,
            IPostRepository postRepository,
            IGenreRepository genreRepository,
            IPostLikeRepository postLikeRepository,
            ICommentRepository commentRepository,
            IMapper mapper)
        {
            _currentUserService = currentUserService;
            _postRepository = postRepository;
            _genreRepository = genreRepository;
            _postLikeRepository = postLikeRepository;
            _commentRepository = commentRepository;
            _mapper = mapper;
        }

        public async Task<PostDTO> Handle(UpdatePostGenresCommand request, CancellationToken cancellationToken)
        {
            int currentUserId = _currentUserService.CurrentUserId;

            // Tracked and author-less, for the same reason as UpdatePostCaptionCommandHandler:
            // UpdateAsync marks the whole reachable graph Modified, and the author's
            // ConcurrencyStamp is a concurrency token.
            Domain.Post post = await _postRepository.GetPostWithGenresAsync(request.PostId)
                ?? throw new NotFoundException($"Post with ID {request.PostId} not found.");

            // 404 before 403, so a wrong id never comes back as "you're not allowed".
            if (post.AuthorId != currentUserId)
                throw new ForbiddenException("Only the author can edit this post.");

            UpdatePostGenresCommandValidator validator = new UpdatePostGenresCommandValidator(_genreRepository);
            ValidationResult validationResult = await validator.ValidateAsync(request, cancellationToken);

            if (validationResult.Errors.Any())
                throw new BadRequestException("Invalid genres", validationResult);

            post.Genres = await _genreRepository.GetByIdsAsync(request.GenreIds);
            await _postRepository.UpdateAsync(post);

            // Re-read with the author for the response DTO; the copy above never carried one.
            Domain.Post updatedPost = await _postRepository.GetPostWithAuthorAsync(request.PostId)
                ?? throw new NotFoundException($"Post with ID {request.PostId} not found.");

            PostDTO postDTO = _mapper.Map<PostDTO>(updatedPost);
            postDTO.Liked = await _postLikeRepository.HasUserLikedPost(currentUserId, updatedPost.Id);
            postDTO.CommentsCount = await _commentRepository.GetCommentsCountAsync(updatedPost.Id);

            return postDTO;
        }
    }
}
