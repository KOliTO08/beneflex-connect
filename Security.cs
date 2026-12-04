using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace BeneflexConnect
{
    // ======================================================================
    //  PROBLEM C (General manager): "anyone can read the information on the
    //  sales people's tablets". Everything security-related lives here.
    // ======================================================================

    /// <summary>PBKDF2 password hashing: stored as "salt:hash" (both Base64).</summary>
    public static class PasswordHasher
    {
        private const int SaltSize = 16, KeySize = 32, Iterations = 100_000;

        public static string Hash(string password)
        {
            byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
            byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
            return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(key)}";
        }

        public static bool Verify(string password, string stored)
        {
            var parts = stored.Split(':');
            if (parts.Length != 2) return false;
            try
            {
                byte[] salt = Convert.FromBase64String(parts[0]);
                byte[] expected = Convert.FromBase64String(parts[1]);
                byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// Encrypts the data files with AES-256-GCM.
    /// File format:  [12 bytes nonce][16 bytes tag][cipher text]
    ///
    /// Where does the key come from?
    /// The key is random, stored in "beneflex.key" and protected with Windows DPAPI
    /// (only this Windows account on this computer can read it).
    /// </summary>
    public static class SecureStore
    {
        private const int NonceSize = 12, TagSize = 16;
        private static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly string LocalKeyPath = Path.Combine(BaseDir, "beneflex.key");
        private static byte[]? key;

        private static byte[] Key => key ??= LoadOrCreateLocalKey();

        private static byte[] LoadOrCreateLocalKey()
        {
            if (File.Exists(LocalKeyPath))
                return ProtectedData.Unprotect(File.ReadAllBytes(LocalKeyPath), null, DataProtectionScope.CurrentUser);
            byte[] newKey = RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(LocalKeyPath, ProtectedData.Protect(newKey, null, DataProtectionScope.CurrentUser));
            return newKey;
        }

        // ---------------- encrypt / decrypt ----------------
        private static byte[] Encrypt(byte[] k, string text)
        {
            byte[] plain = Encoding.UTF8.GetBytes(text);
            byte[] nonce = RandomNumberGenerator.GetBytes(NonceSize);
            byte[] cipher = new byte[plain.Length];
            byte[] tag = new byte[TagSize];
            using (var aes = new AesGcm(k, TagSize))
                aes.Encrypt(nonce, plain, cipher, tag);

            byte[] all = new byte[NonceSize + TagSize + cipher.Length];
            nonce.CopyTo(all, 0);
            tag.CopyTo(all, NonceSize);
            cipher.CopyTo(all, NonceSize + TagSize);
            return all;
        }

        private static string Decrypt(byte[] k, byte[] all)
        {
            var nonce = all.AsSpan(0, NonceSize);
            var tag = all.AsSpan(NonceSize, TagSize);
            var cipher = all.AsSpan(NonceSize + TagSize);
            byte[] plain = new byte[cipher.Length];
            using (var aes = new AesGcm(k, TagSize))
                aes.Decrypt(nonce, cipher, tag, plain);   // throws if the file was changed
            return Encoding.UTF8.GetString(plain);
        }

        public static void WriteEncrypted(string path, string text) => File.WriteAllBytes(path, Encrypt(Key, text));

        public static string ReadEncrypted(string path)
        {
            // FileShare.ReadWrite: another program may have the file open
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var ms = new MemoryStream();
            fs.CopyTo(ms);
            return Decrypt(Key, ms.ToArray());
        }
    }

    /// <summary>
    /// Remembers the time of the last mouse / keyboard action in the whole application.
    /// The dashboard locks itself when nobody has touched the tablet for N minutes.
    /// </summary>
    public sealed class IdleWatcher : IMessageFilter
    {
        public static readonly IdleWatcher Instance = new IdleWatcher();
        public DateTime LastActivity { get; private set; } = DateTime.Now;

        private const int WM_KEYDOWN = 0x0100, WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201,
                          WM_RBUTTONDOWN = 0x0204, WM_MOUSEWHEEL = 0x020A, WM_POINTERDOWN = 0x0246;

        public bool PreFilterMessage(ref System.Windows.Forms.Message m)
        {
            if (m.Msg is WM_KEYDOWN or WM_MOUSEMOVE or WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MOUSEWHEEL or WM_POINTERDOWN)
                LastActivity = DateTime.Now;
            return false;   // never block the message, only watch it
        }

        public void Reset() => LastActivity = DateTime.Now;
        public TimeSpan IdleTime => DateTime.Now - LastActivity;
    }
}
