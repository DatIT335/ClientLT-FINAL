using System;
using NAudio.Wave;

namespace ClientLT.Media
{
    public class AudioPlayer
    {
        private IWavePlayer _waveOut;
        private BufferedWaveProvider _waveProvider;

        public AudioPlayer()
        {
            // Cấu hình định dạng âm thanh (Phải khớp với cấu hình bên Server)
            // 8000Hz, 16 bit, 1 kênh (Mono)
            WaveFormat format = new WaveFormat(8000, 16, 1);

            _waveOut = new WaveOutEvent();
            _waveProvider = new BufferedWaveProvider(format)
            {
                // Thiết lập bộ đệm để tránh giật tiếng và tràn bộ nhớ khi mạng không ổn định
                DiscardOnBufferOverflow = true
            };

            _waveOut.Init(_waveProvider);
            _waveOut.Play();
        }

        /// <summary>
        /// Thuộc tính điều chỉnh âm lượng (Giá trị từ 0.0f đến 1.0f)
        /// Dùng để kết nối với Volume Slider và nút Mute trên giao diện.
        /// </summary>
        public float Volume
        {
            get => _waveOut.Volume;
            set => _waveOut.Volume = value;
        }

        // Hàm này được gọi khi nhận được packet AUDIO từ mạng
        public void PlayAudio(byte[] audioData)
        {
            if (audioData != null && audioData.Length > 0)
            {
                try
                {
                    // Đưa dữ liệu âm thanh đã giải mã vào hàng đợi để phát ra loa
                    _waveProvider.AddSamples(audioData, 0, audioData.Length);
                }
                catch (Exception)
                {
                    // Tránh crash ứng dụng nếu bộ đệm gặp sự cố nhỏ
                }
            }
        }

        public void Stop()
        {
            _waveOut?.Stop();
            _waveOut?.Dispose();
        }
    }
}