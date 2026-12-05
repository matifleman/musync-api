using FluentValidation;
using Musync.Application.Contracts.Persistance;

namespace Musync.Application.Features.Post
{
    /// <summary>
    /// The genre rules shared by creating a post and editing its genres: between
    /// <see cref="Domain.Post.MinGenres"/> and <see cref="Domain.Post.MaxGenres"/> ids,
    /// no duplicates, all of them existing.
    /// </summary>
    public static class PostGenreIdsRules
    {
        public static IRuleBuilderOptions<T, List<int>> ValidPostGenreIds<T>(
            this IRuleBuilderInitial<T, List<int>> ruleBuilder,
            IGenreRepository genreRepository)
        {
            // Stop at the first failure, so a list of unknown ids that is also too long
            // reports one error and never hits the database.
            return ruleBuilder
                .Cascade(CascadeMode.Stop)
                .NotNull()
                .WithMessage("GenreIds is required.")
                .Must(ids => ids.Count >= Domain.Post.MinGenres && ids.Count <= Domain.Post.MaxGenres)
                .WithMessage($"Select between {Domain.Post.MinGenres} and {Domain.Post.MaxGenres} genres.")
                .Must(ids => ids.Distinct().Count() == ids.Count)
                .WithMessage("Duplicate genre ids are not allowed.")
                .MustAsync(async (ids, cancellationToken) =>
                {
                    List<Domain.Genre> found = await genreRepository.GetByIdsAsync(ids);
                    return found.Count == ids.Count;
                })
                .WithMessage("One or more genres do not exist.");
        }
    }
}
