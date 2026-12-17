using System.Security.Cryptography;

namespace Quire.Web.Services;

public interface IOrderNumberGenerator
{
    string Next();
}

/// <summary>
/// Creates numbers such as QR-261216-7F3KM9. The random part means a customer cannot guess other
/// order numbers or work out how many orders the shop receives.
/// </summary>
public class OrderNumberGenerator(TimeProvider clock) : IOrderNumberGenerator
{
    // No I, L, O or U, so a number read over the phone is hard to mishear.
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    public string Next() =>
        $"QR-{clock.GetUtcNow():yyMMdd}-{RandomNumberGenerator.GetString(Alphabet, 6)}";
}
