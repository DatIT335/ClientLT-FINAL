using System;

namespace ClientLT.Models // Nhớ đổi thành ServerLT.Models khi copy sang Server
{
    public class LoginDTO
    {
        public string Username { get; set; }
        public string Password { get; set; }
    }
}