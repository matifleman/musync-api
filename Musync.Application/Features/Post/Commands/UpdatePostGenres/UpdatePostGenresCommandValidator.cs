using FluentValidation;
using Musync.Application.Contracts.Persistance;

namespace Musync.Application.Features.Post.Commands.UpdatePostGenres
{
    public sealed class UpdatePostGenresCommandValidator : AbstractValidator<UpdatePostGenresCommand>
    {
        public UpdatePostGenresCommandValidator(IGenreRepository genreRepository)
        {
            RuleFor(command => command.GenreIds)
                .ValidPostGenreIds(genreRepository);
        }
    }
}
