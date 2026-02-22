using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ClientLT.Security
{
    /// <summary>
    /// Dịch vụ mã hóa chuyên dụng cho hệ thống Stream LAN.
    /// Đảm bảo tính bảo mật cho luồng Video và Audio.
    /// </summary>
    public static class EncriptionService
    {
        // --- 1. QUẢN LÝ KHÓA (KEYS) ---

        /// <summary>
        /// TRỌNG TÂM: Khóa tĩnh 32-byte (AES-256).
        /// Sửa lỗi CS0117 và lỗi màn hình đen trên Client.
        /// </summary>
        public static byte[] GetStaticKey()
        {
            // Chuỗi hạt giống (Seed) phải đủ 32 ký tự cho AES-256
            string seed = "12345678901234567890123456789012";
            return Encoding.UTF8.GetBytes(seed);
        }

        /// <summary>
        /// Tạo khóa ngẫu nhiên cho mỗi phiên làm việc thực tế.
        /// </summary>
        public static byte[] GenerateRandomKey()
        {
            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.GenerateKey();
                return aes.Key;
            }
        }

        // --- 2. MÃ HÓA AES (Dùng cho Video/Audio Stream) ---

        public static byte[] EncryptAES(byte[] data, byte[] key, out byte[] iv)
        {
            using (Aes aes = Aes.Create())
            {
                aes.KeySize = 256;
                aes.Key = key;
                aes.GenerateIV();
                iv = aes.IV; // Xuất IV để gửi kèm gói tin qua mạng LAN

                using (var encryptor = aes.CreateEncryptor())
                {
                    return encryptor.TransformFinalBlock(data, 0, data.Length);
                }
            }
        }

        /// <summary>
        /// Giải mã AES với khối bảo vệ Try-Catch để tránh sập ứng dụng Client.
        /// </summary>
        public static byte[] DecryptAES(byte[] cipherText, byte[] key, byte[] iv)
        {
            try
            {
                using (Aes aes = Aes.Create())
                {
                    aes.KeySize = 256;
                    aes.Key = key;
                    aes.IV = iv;
                    aes.Padding = PaddingMode.PKCS7; // Đảm bảo trùng khớp với Server

                    using (var decryptor = aes.CreateDecryptor())
                    {
                        return decryptor.TransformFinalBlock(cipherText, 0, cipherText.Length);
                    }
                }
            }
            catch (Exception ex)
            {
                // Trả về null nếu giải mã thất bại thay vì làm sập ứng dụng
                Console.WriteLine("Lỗi giải mã AES: " + ex.Message);
                return null;
            }
        }

        // --- 3. MÃ HÓA RSA (Dùng cho Mật khẩu/Chứng thực) ---

        public static byte[] EncryptRSA(string plainText, string publicKeyXML)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                rsa.FromXmlString(publicKeyXML);
                return rsa.Encrypt(Encoding.UTF8.GetBytes(plainText), false);
            }
        }

        public static string DecryptRSA(byte[] encryptedData, string privateKeyXML)
        {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
            {
                rsa.FromXmlString(privateKeyXML);
                byte[] decryptedBytes = rsa.Decrypt(encryptedData, false);
                return Encoding.UTF8.GetString(decryptedBytes);
            }
        }
    }
}