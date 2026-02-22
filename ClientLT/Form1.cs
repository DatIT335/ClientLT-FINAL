using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using ClientLT.Network;
using ClientLT.Security;
using ClientLT.Models;
using ClientLT.Media;

namespace ClientLT
{
    public partial class Form1 : Form
    {
        #region --- BIẾN THÀNH PHẦN ---
        // UI Đăng nhập
        private TextBox txtIP, txtUser, txtPass;
        private Button btnConnect, btnLogout;
        private Panel pnlHeader;

        // UI Hiển thị & Điều khiển
        private PictureBox picDisplay;
        private Label lblStatus;
        private Panel pnlControls;
        private Button btnSnapshot, btnRecord, btnHistory, btnFullScreen, btnMute;
        private TrackBar volSlider;
        private Label lblVolInfo;

        // Logic & Trạng thái
        private TcpClientService _network = new TcpClientService();
        private AudioPlayer _audioPlayer = new AudioPlayer();
        private List<string> _clientLogs = new List<string>();
        private bool _isRecording = false;
        private string _recordPath = "";
        private bool _isMuted = false;
        private float _lastVolume = 0.5f;

        // Lưu trạng thái cửa sổ trước khi FullScreen
        private FormBorderStyle _oldStyle;
        private FormWindowState _oldState;

        private static readonly byte[] _sessionKey = EncriptionService.GetStaticKey();
        #endregion

        public Form1()
        {
            SetupUI();

            // Đăng ký nhận dữ liệu
            _network.OnMediaReceived += HandleMedia;
            _network.OnConnectionError += (msg) => {
                UpdateStatus(msg, Color.Red);
                AddLocalLog("LỖI: " + msg);
            };

            // Xử lý phím tắt ESC để thoát FullScreen
            this.KeyPreview = true;
            this.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Escape && this.FormBorderStyle == FormBorderStyle.None)
                    ToggleFullScreen();
            };

            // Đảm bảo dừng mọi hoạt động khi đóng Form
            this.FormClosing += (s, e) => {
                StopRecording();
                _audioPlayer?.Stop();
                _network?.CloseConnection();
            };
        }

        #region --- THIẾT KẾ GIAO DIỆN ---
        private void SetupUI()
        {
            this.Text = "ClientLT Professional - LAN Streaming";
            this.Size = new Size(1100, 750);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(25, 25, 25);

            // 1. Panel Header (Đăng nhập & Đăng xuất)
            pnlHeader = new Panel { Dock = DockStyle.Top, Height = 65, BackColor = Color.FromArgb(45, 45, 48) };
            txtIP = new TextBox { Text = "127.0.0.1", Location = new Point(20, 22), Width = 100, Font = new Font("Segoe UI", 10) };
            txtUser = new TextBox { PlaceholderText = "User", Location = new Point(130, 22), Width = 100, Font = new Font("Segoe UI", 10) };
            txtPass = new TextBox { PlaceholderText = "Pass", PasswordChar = '*', Location = new Point(240, 22), Width = 100, Font = new Font("Segoe UI", 10) };

            btnConnect = new Button
            {
                Text = "KẾT NỐI",
                Location = new Point(350, 18),
                Size = new Size(100, 32),
                BackColor = Color.DodgerBlue,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnConnect.Click += async (s, e) => await DoConnect();

            // CẬP NHẬT: Tăng Width lên 130 để hiện đủ chữ "ĐĂNG XUẤT"
            btnLogout = new Button
            {
                Text = "ĐĂNG XUẤT",
                Location = new Point(465, 18),
                Size = new Size(130, 32),
                BackColor = Color.DarkRed,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Visible = false,
                Font = new Font("Segoe UI", 9, FontStyle.Bold)
            };
            btnLogout.Click += (s, e) => DoLogout();

            pnlHeader.Controls.AddRange(new Control[] { txtIP, txtUser, txtPass, btnConnect, btnLogout });

            // 2. PictureBox hiển thị Video
            picDisplay = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.Black, SizeMode = PictureBoxSizeMode.StretchImage };

            // 3. Panel điều khiển nổi (Overlay)
            pnlControls = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.FromArgb(180, 0, 0, 0),
                Visible = false
            };

            btnSnapshot = new Button { Text = "📸 Chụp", Size = new Size(75, 35), Location = new Point(15, 12), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnSnapshot.Click += (s, e) => TakeSnapshot();

            btnRecord = new Button { Text = "🔴 Quay", Size = new Size(75, 35), Location = new Point(95, 12), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnRecord.Click += (s, e) => ToggleRecording();

            btnHistory = new Button { Text = "📜 Nhật ký", Size = new Size(85, 35), Location = new Point(175, 12), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnHistory.Click += (s, e) => ShowHistory();

            btnMute = new Button { Text = "🔊", Size = new Size(40, 35), Location = new Point(275, 12), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            btnMute.Click += (s, e) => ToggleMute();

            volSlider = new TrackBar { Minimum = 0, Maximum = 100, Value = 50, Size = new Size(120, 45), Location = new Point(320, 12), TickStyle = TickStyle.None };
            volSlider.ValueChanged += (s, e) => {
                float vol = volSlider.Value / 100f;
                _audioPlayer.Volume = vol;
                lblVolInfo.Text = $"Vol: {volSlider.Value}%";
                btnMute.Text = vol > 0 ? "🔊" : "🔇";
            };

            lblVolInfo = new Label { Text = "Vol: 50%", ForeColor = Color.White, Location = new Point(445, 20), AutoSize = true };

            btnFullScreen = new Button
            {
                Text = "📺 Toàn màn hình",
                Size = new Size(130, 35),
                Location = new Point(510, 12),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            btnFullScreen.Click += (s, e) => ToggleFullScreen();

            pnlControls.Controls.AddRange(new Control[] { btnSnapshot, btnRecord, btnHistory, btnMute, volSlider, lblVolInfo, btnFullScreen });

            // 4. Thanh trạng thái dưới cùng
            lblStatus = new Label { Dock = DockStyle.Bottom, Height = 25, ForeColor = Color.Yellow, Text = " Sẵn sàng", BackColor = Color.Black, TextAlign = ContentAlignment.MiddleLeft };

            this.Controls.Add(picDisplay);
            picDisplay.Controls.Add(pnlControls);
            this.Controls.AddRange(new Control[] { pnlHeader, lblStatus });
        }
        #endregion

        #region --- CHI TIẾT LOGIC CÁC CHỨC NĂNG ---
        private void TakeSnapshot()
        {
            if (picDisplay.Image == null) return;
            try
            {
                // SỬA LỖI: Tạo bản sao (Clone) Bitmap để tránh lỗi GDI+ xung đột tài nguyên
                using (Bitmap bmp = new Bitmap(picDisplay.Image))
                {
                    string fileName = $"Snapshot_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, fileName);
                    bmp.Save(path, ImageFormat.Jpeg);
                    AddLocalLog($"Đã chụp ảnh: {fileName}");
                    UpdateStatus("Đã lưu ảnh chụp màn hình!", Color.Lime);
                }
            }
            catch (Exception ex) { UpdateStatus("Lỗi chụp ảnh: " + ex.Message, Color.Red); }
        }

        private void ToggleFullScreen()
        {
            if (this.FormBorderStyle != FormBorderStyle.None)
            {
                _oldStyle = this.FormBorderStyle;
                _oldState = this.WindowState;
                this.FormBorderStyle = FormBorderStyle.None;
                this.WindowState = FormWindowState.Maximized;
                pnlHeader.Visible = false;
                btnFullScreen.Text = "Thoát Full";
            }
            else
            {
                this.FormBorderStyle = _oldStyle;
                this.WindowState = _oldState;
                pnlHeader.Visible = true;
                btnFullScreen.Text = "📺 Toàn màn hình";
            }
        }

        private void ToggleMute()
        {
            if (!_isMuted)
            {
                _lastVolume = _audioPlayer.Volume;
                _audioPlayer.Volume = 0;
                volSlider.Value = 0;
                btnMute.Text = "🔇";
                _isMuted = true;
            }
            else
            {
                _audioPlayer.Volume = _lastVolume > 0 ? _lastVolume : 0.5f;
                volSlider.Value = (int)(_audioPlayer.Volume * 100);
                btnMute.Text = "🔊";
                _isMuted = false;
            }
        }

        private void ToggleRecording()
        {
            if (!_isRecording)
            {
                _recordPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"Record_{DateTime.Now:yyyyMMdd_HHmmss}");
                Directory.CreateDirectory(_recordPath);
                _isRecording = true;
                btnRecord.Text = "⏹ Dừng";
                btnRecord.BackColor = Color.Red;
                AddLocalLog("Bắt đầu ghi lại video.");
                UpdateStatus("Đang ghi hình...", Color.Red);
            }
            else { StopRecording(); }
        }

        private void StopRecording()
        {
            if (!_isRecording) return;
            _isRecording = false;
            btnRecord.Text = "🔴 Quay";
            btnRecord.BackColor = Color.Transparent;
            AddLocalLog("Kết thúc và lưu bản ghi video.");
            UpdateStatus("Ghi hình hoàn tất.", Color.Yellow);
        }

        private void ShowHistory()
        {
            Form frm = new Form { Text = "Nhật ký hoạt động", Size = new Size(450, 500), StartPosition = FormStartPosition.CenterParent };
            ListBox lst = new ListBox { Dock = DockStyle.Fill, Font = new Font("Consolas", 9) };
            foreach (var log in _clientLogs) lst.Items.Add(log);
            frm.Controls.Add(lst);
            frm.ShowDialog();
        }

        private void DoLogout()
        {
            _network.CloseConnection();
            pnlControls.Visible = false;
            btnLogout.Visible = false;
            btnConnect.Enabled = true;
            picDisplay.Image = null;
            AddLocalLog("Người dùng đã đăng xuất.");
            UpdateStatus("Đã ngắt kết nối an toàn.", Color.Yellow);
        }

        private async Task DoConnect()
        {
            btnConnect.Enabled = false;
            UpdateStatus("Đang xác thực...", Color.Cyan);
            var login = new LoginDTO { Username = txtUser.Text, Password = txtPass.Text };
            if (await _network.ConnectAsync(txtIP.Text, 8888, login))
            {
                pnlControls.Visible = true;
                btnLogout.Visible = true;
                AddLocalLog($"Đăng nhập thành công: {txtUser.Text}");
                UpdateStatus("Kết nối thành công!", Color.Lime);
            }
            else { btnConnect.Enabled = true; }
        }

        private void HandleMedia(MediaPacket packet)
        {
            try
            {
                byte[] data = EncriptionService.DecryptAES(packet.Data, _sessionKey, packet.IV);
                if (data == null) return;

                if (packet.Type == "VIDEO")
                {
                    this.Invoke((MethodInvoker)delegate {
                        using (var ms = new MemoryStream(data))
                        {
                            Image img = Image.FromStream(ms);
                            picDisplay.Image = img;

                            // SỬA LỖI GDI+: Clone frame khi đang ghi hình
                            if (_isRecording)
                            {
                                using (Bitmap frameBmp = new Bitmap(img))
                                {
                                    string frameFile = Path.Combine(_recordPath, $"F_{DateTime.Now:HHmmss_fff}.jpg");
                                    frameBmp.Save(frameFile, ImageFormat.Jpeg);
                                }
                            }
                        }
                    });
                }
                else if (packet.Type == "AUDIO")
                {
                    _audioPlayer.PlayAudio(data);
                }
            }
            catch { }
        }

        private void AddLocalLog(string msg) => _clientLogs.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");

        private void UpdateStatus(string m, Color c)
        {
            if (lblStatus.InvokeRequired) { this.Invoke(new Action(() => UpdateStatus(m, c))); return; }
            lblStatus.Text = " " + m; lblStatus.ForeColor = c;
        }
        #endregion
    }
}