using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace SpireAutopilot;

internal interface ICredentialStore
{
    string Read(string scope, string reference);
    string Create(string scope, string secret);
    void Delete(string scope, string reference);
}

internal sealed class WindowsCredentialStore : ICredentialStore
{
    public string Read(string scope, string reference) => WindowsSecret.Unprotect(reference);
    public string Create(string scope, string secret) => WindowsSecret.Protect(secret);
    public void Delete(string scope, string reference) { } // DPAPI ciphertext lives in the config.
}

// Use the login keychain directly. No command-line arguments, environment variables or helper processes.
internal sealed class MacKeychain : ICredentialStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string Core = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string Prefix = "keychain:v1:";
    private static readonly byte[] Service = Encoding.UTF8.GetBytes("SpireAutopilot API Key");

    [DllImport(Security)]
    private static extern int SecKeychainAddGenericPassword(IntPtr chain, uint serviceSize, byte[] service,
        uint accountSize, byte[] account, uint size, byte[] data, IntPtr item);
    [DllImport(Security)]
    private static extern int SecKeychainFindGenericPassword(IntPtr chain, uint serviceSize, byte[] service,
        uint accountSize, byte[] account, out uint size, out IntPtr data, out IntPtr item);
    [DllImport(Security)] private static extern int SecKeychainItemFreeContent(IntPtr attributes, IntPtr data);
    [DllImport(Security)] private static extern int SecKeychainItemDelete(IntPtr item);
    [DllImport(Core)] private static extern void CFRelease(IntPtr item);

    private static void Check(int status)
    {
        if (status != 0)
            throw new CryptographicException($"无法访问 macOS 钥匙串（{status}）。请解锁并允许游戏访问，或重新填写 API Key。");
    }

    public string Create(string scope, string secret)
    {
        string id = Guid.NewGuid().ToString("N");
        var account = Encoding.UTF8.GetBytes(scope + ":" + id);
        var bytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            Check(SecKeychainAddGenericPassword(IntPtr.Zero, (uint)Service.Length, Service,
                (uint)account.Length, account, (uint)bytes.Length, bytes, IntPtr.Zero));
            return Prefix + id;
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    public string Read(string scope, string reference) => Access(scope, reference, false);
    public void Delete(string scope, string reference) => Access(scope, reference, true);

    private static string Access(string scope, string reference, bool delete)
    {
        if (!reference.StartsWith(Prefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(reference[Prefix.Length..], "N", out var id))
        {
            if (delete) return "";
            throw new CryptographicException("无法读取旧版或 Windows 凭据，请重新填写 API Key。");
        }
        var account = Encoding.UTF8.GetBytes(scope + ":" + id.ToString("N"));
        int status = SecKeychainFindGenericPassword(IntPtr.Zero, (uint)Service.Length, Service,
            (uint)account.Length, account, out uint size, out var data, out var item);
        if (delete && status == -25300) return ""; // errSecItemNotFound
        Check(status);
        try
        {
            if (!delete) return Marshal.PtrToStringUTF8(data, checked((int)size))!;
            Check(SecKeychainItemDelete(item));
            return "";
        }
        finally
        {
            if (data != IntPtr.Zero) SecKeychainItemFreeContent(IntPtr.Zero, data);
            if (item != IntPtr.Zero) CFRelease(item);
        }
    }
}
