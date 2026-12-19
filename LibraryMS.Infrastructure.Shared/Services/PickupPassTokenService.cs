using System.Security.Cryptography;
using System.Text;
using LibraryMS.Core.Application.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace LibraryMS.Infrastructure.Shared.Services
{
    public class PickupPassTokenService : IPickupPassTokenService
    {
        private const string ProtectorPurpose = "LibraryMS.PickupPass.v1";
        private readonly IDataProtector _protector;

        public PickupPassTokenService(IDataProtectionProvider dataProtectionProvider)
        {
            _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        }

        public PickupPassToken Generate()
        {
            var bytes = RandomNumberGenerator.GetBytes(32);

            var plainText = Convert.ToBase64String(bytes)
                .Replace('+', '-')
                .Replace('/', '_')
                .TrimEnd('=');

            return new PickupPassToken(
                plainText,
                ComputeHash(plainText),
                _protector.Protect(plainText));
        }

        public string ComputeHash(string token)
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        public string Decrypt(string encryptedToken)
        {
            return _protector.Unprotect(encryptedToken);
        }
    }
}
