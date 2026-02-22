using System;

namespace ClientLT.Models
{
    public class MediaPacket
    {
        public string Type { get; set; } // VIDEO hoặc AUDIO
        public byte[] Data { get; set; } // Dữ liệu đã mã hóa
        public byte[] IV { get; set; }   // Vectơ khởi tạo AES
    }
}