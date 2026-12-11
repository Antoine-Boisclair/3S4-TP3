// https://crackstation.net/
// https://www.mscs.dal.ca/~selinger/md5collision/

using System;
using BCrypt.Net;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace consoleApp
{
    class DonneesSecurite
    {
        public static string Encrypter(string input)
        {
            /*string result = "";
            foreach (char c in input)
            {
                char t = (char)(c * 2);
                result += t;
            }
            return result;*/
            byte[] cle = GestionnaireCle.ObtenirCle();
            using var aes = Aes.Create();
            aes.Key = cle;
            aes.GenerateIV();
            using var encryptor = aes.CreateEncryptor();
            byte[] plainBytes = Encoding.UTF8.GetBytes(input);
            byte[] cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

            byte[] resultat = new byte[aes.IV.Length + cipherBytes.Length];
            Buffer.BlockCopy(aes.IV, 0, resultat, 0, aes.IV.Length);
            Buffer.BlockCopy(cipherBytes, 0, resultat, aes.IV.Length, cipherBytes.Length);
            return Convert.ToBase64String(resultat);

        }

        public static string Decrypter(string input)
        {
            /*string result = "";
            foreach (char c in input)
            {
                char t = (char)(c / 2);
                result += t;
            }
            return result;*/
            byte[] cle = GestionnaireCle.ObtenirCle();
            byte[] donnees = Convert.FromBase64String(input);

            using var aes = Aes.Create();
            aes.Key = cle;

            byte[] iv = new byte[16];
            byte[] cipherBytes = new byte[donnees.Length - iv.Length];
            Buffer.BlockCopy(donnees, 0, iv, 0, iv.Length);
            Buffer.BlockCopy(donnees, iv.Length, cipherBytes, 0, cipherBytes.Length);
            aes.IV = iv;

            using var decryptor = aes.CreateDecryptor();
            byte[] plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
            return Encoding.UTF8.GetString(plainBytes);
        }

        // fonctions permettant le hachage des mots de passe
        public static string HacherLeMotDePasse(string input)
        {
            // Utilise la chaîne d'entrée pour calculer le hachage MD5
            /*using (System.Security.Cryptography.MD5 md5 = System.Security.Cryptography.MD5.Create())
            {
                byte[] inputBytes = System.Text.Encoding.ASCII.GetBytes(input);
                byte[] hashBytes = md5.ComputeHash(inputBytes);
                return Convert.ToHexString(hashBytes); // Requiert .NET 5+
            }*/
            return BCrypt.Net.BCrypt.HashPassword(input, workFactor : 12);
        }
        
        public static bool VerifierLeMotDePasse(string motDePasse, string hache)
        {
            // Calcule le hachage MD5 du mot de passe fourni et le compare avec le haché stocké
            /* return hache == DonneesSecurite.HacherLeMotDePasse(motDePasse);*/
            try
            {
                return BCrypt.Net.BCrypt.Verify(motDePasse, hache);
            }
            catch (SaltParseException)
            {
                return false;
            }
        }
        
    }
    internal static class GestionnaireCle
    {
        private static byte[] _cleEnMemoire;

        public static byte[] ObtenirCle()
        {
            if (_cleEnMemoire != null) return _cleEnMemoire;

            var dossier = Path.Combine("..", "data", "data");
            Directory.CreateDirectory(dossier);
            var cheminCle = Path.Combine(dossier, "aes.key");

            if (File.Exists(cheminCle))
            {
                byte[] protegee = File.ReadAllBytes(cheminCle);
                _cleEnMemoire = DeprotegerSiPossible(protegee);
                return _cleEnMemoire;
            }

            byte[] nouvelleCle = RandomNumberGenerator.GetBytes(32);
            byte[] aEcrire = ProtegerSiPossible(nouvelleCle);
            File.WriteAllBytes(cheminCle, aEcrire);

            _cleEnMemoire = nouvelleCle;
            return _cleEnMemoire;
        }

        private static byte[] ProtegerSiPossible(byte[] cle)
        {
            if (!OperatingSystem.IsWindows()) return cle;
            return ProtectedData.Protect(cle, null, DataProtectionScope.CurrentUser);
        }

        private static byte[] DeprotegerSiPossible(byte[] donnees)
        {
            if (!OperatingSystem.IsWindows()) return donnees;
            return ProtectedData.Unprotect(donnees, null, DataProtectionScope.CurrentUser);
        }
    }
}
