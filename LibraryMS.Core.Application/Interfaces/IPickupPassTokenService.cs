namespace LibraryMS.Core.Application.Interfaces
{
    public interface IPickupPassTokenService
    {
        PickupPassToken Generate();
        string ComputeHash(string token);
        string Decrypt(string encryptedToken);
    }

    public sealed record PickupPassToken(string PlainText, string Hash, string Encrypted);
}
