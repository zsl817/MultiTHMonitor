using System.Security.Cryptography;

namespace MultiTHMonitor.Core.Helpers;

/// <summary>
/// 密码哈希工具：基于 PBKDF2（RFC 2898）加盐哈希，用于安全存储与校验用户密码。
/// 格式：{迭代次数}.{盐(Base64)}.{哈希(Base64)}
/// </summary>
public static class PasswordHasher
{
    // 迭代次数：足够高以抵御暴力破解，同时兼顾单机性能。
    private const int Iterations = 100_000;

    // 盐长度（字节）。
    private const int SaltSize = 16;

    // 哈希输出长度（字节）。
    private const int HashSize = 32;

    /// <summary>
    /// 对明文密码进行加盐哈希，返回可存储的字符串。
    /// </summary>
    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);

        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    /// <summary>
    /// 校验明文密码与已存储的哈希是否匹配。
    /// </summary>
    /// <param name="password">待校验的明文密码。</param>
    /// <param name="storedHash">已存储的哈希字符串（Hash 方法产出的格式）。</param>
    public static bool Verify(string password, string storedHash)
    {
        if (string.IsNullOrEmpty(storedHash))
        {
            return false;
        }

        var parts = storedHash.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        try
        {
            var iterations = int.Parse(parts[0]);
            var salt = Convert.FromBase64String(parts[1]);
            var expectedHash = Convert.FromBase64String(parts[2]);

            var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }
}
