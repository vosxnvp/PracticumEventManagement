using PracticumEventManagement.Domain.Entities;

namespace PracticumEventManagement.Application.Interfaces;

public interface IJwtTokenService
{
    string GenerateToken(User user);
}
