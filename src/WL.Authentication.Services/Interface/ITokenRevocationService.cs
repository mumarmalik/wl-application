using System.Threading.Tasks;

namespace WL.Authentication.Services.Interface
{
    public interface ITokenRevocationService
    {
        Task RevokeAsync(object tokenEntry);
        Task<bool> IsRevokedByIdAsync(string id);
    }
}
