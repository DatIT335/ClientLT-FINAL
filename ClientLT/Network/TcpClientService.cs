using System;
using System.Net.Sockets;
using System.Net.Security;
using System.Threading.Tasks;
using System.Text.Json;
using System.IO;
using ClientLT.Models;

namespace ClientLT.Network
{
    public class TcpClientService
    {
        private TcpClient _client;
        private SslStream _sslStream;
        private bool _isConnected;

        // Sự kiện báo về Form1 khi nhận được gói tin Media (Video/Audio)
        public event Action<MediaPacket> OnMediaReceived;
        // Sự kiện báo lỗi hoặc ngắt kết nối
        public event Action<string> OnConnectionError;

        public async Task<bool> ConnectAsync(string ip, int port, LoginDTO login)
        {
            try
            {
                _client = new TcpClient();
                // Kết nối tới IP Server trong mạng LAN
                await _client.ConnectAsync(ip, port);

                // Khởi tạo SslStream. 
                // Tham số cuối cùng trả về 'true' để chấp nhận chứng chỉ tự ký của Server trong mạng LAN.
                _sslStream = new SslStream(_client.GetStream(), false, (s, cert, chain, err) => true);

                // Thực hiện bắt tay (Handshake) SSL bảo mật
                await _sslStream.AuthenticateAsClientAsync("ServerLT_LAN_Service");

                // Gửi dữ liệu Đăng nhập (Sử dụng JSON và Length-Prefix)
                byte[] jsonBytes = JsonSerializer.SerializeToUtf8Bytes(login);
                byte[] lengthHeader = BitConverter.GetBytes(jsonBytes.Length); // 4 byte độ dài

                await _sslStream.WriteAsync(lengthHeader, 0, lengthHeader.Length);
                await _sslStream.WriteAsync(jsonBytes, 0, jsonBytes.Length);
                await _sslStream.FlushAsync();

                _isConnected = true;

                // Khởi động luồng nhận dữ liệu liên tục không làm treo giao diện
                _ = Task.Run(ReceiveLoopAsync);

                return true;
            }
            catch (Exception ex)
            {
                OnConnectionError?.Invoke("Lỗi kết nối: " + ex.Message);
                return false;
            }
        }

        private async Task ReceiveLoopAsync()
        {
            try
            {
                while (_isConnected && _client.Connected)
                {
                    // Bước 1: Đọc Header (4 bytes) để lấy độ dài gói tin
                    byte[] sizeBuffer = new byte[4];
                    int bytesRead = await ReadExactlyAsync(_sslStream, sizeBuffer, 4);
                    if (bytesRead < 4) break;

                    int size = BitConverter.ToInt32(sizeBuffer, 0);

                    // Bước 2: Đọc dữ liệu JSON dựa trên độ dài đã lấy được
                    byte[] messageBuffer = new byte[size];
                    int totalRead = await ReadExactlyAsync(_sslStream, messageBuffer, size);
                    if (totalRead < size) break;

                    // Bước 3: Chuyển đổi JSON thành đối tượng MediaPacket
                    var packet = JsonSerializer.Deserialize<MediaPacket>(messageBuffer);
                    if (packet != null)
                    {
                        // Gửi gói tin về cho UI xử lý (hiện ảnh hoặc phát tiếng)
                        OnMediaReceived?.Invoke(packet);
                    }
                }
            }
            catch (Exception ex)
            {
                OnConnectionError?.Invoke("Ngắt kết nối khỏi Server: " + ex.Message);
            }
            finally
            {
                CloseConnection();
            }
        }

        // Hàm đảm bảo đọc chính xác và đầy đủ số lượng byte được yêu cầu từ luồng dữ liệu mạng
        private async Task<int> ReadExactlyAsync(Stream stream, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = await stream.ReadAsync(buffer, offset, count - offset);
                if (read == 0) return offset; // Socket bị đóng
                offset += read;
            }
            return offset;
        }

        /// <summary>
        /// Hàm đóng kết nối an toàn (Dùng cho nút ĐĂNG XUẤT)
        /// </summary>
        public void CloseConnection()
        {
            _isConnected = false;
            _sslStream?.Dispose();
            _client?.Close();
        }
    }
}