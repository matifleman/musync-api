using MediatR;
using Musync.Application.DTOs;

namespace Musync.Application.Features.User.Commands.UpdateProfile
{
    // Bio is replaced on every call: omitting it or sending an empty string clears it.
    public sealed record UpdateProfileCommand(string FirstName, string LastName, string UserName, string? Bio = null) : IRequest<CurrentUserDTO>;
}
