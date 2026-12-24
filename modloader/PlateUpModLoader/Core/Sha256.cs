using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PlateUpModLoader.Core
{
    public static class Sha256
    {
        /// <summary>Lowercase hex SHA-256 of a file.</summary>
        public static string OfFile(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
