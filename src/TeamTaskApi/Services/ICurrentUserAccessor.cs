using TeamTaskApi.Models;

namespace TeamTaskApi.Services;

public interface ICurrentUserAccessor
{
    User? CurrentUser { get; set; }
    User GetRequiredUser();
}

public class CurrentUserAccessor : ICurrentUserAccessor
{
    public User? CurrentUser { get; set; }

    public User GetRequiredUser() =>
        CurrentUser ?? throw new InvalidOperationException("İsteği yapan kullanıcı bilgisi bulunamadı.");
}
