using System;
using System.ComponentModel;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class XacThucForm : Form
    {
        private string cheDo = "dang_ky";
        private bool dangXuLy;
        private DateTime guiLaiSau = DateTime.MinValue;
        private readonly Timer demNguoc = new Timer { Interval = 1000 };

        public bool DaDoiMatKhau { get; private set; }

        public XacThucForm()
        {
            InitializeComponent();
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime) return;
            chinh.Click += async delegate { await ThucHienAsync(false); };
            guiMa.Click += async delegate { await ThucHienAsync(true); };
            dong.Click += delegate { Close(); };
            hienMatKhau.CheckedChanged += delegate
            {
                matKhauCu.UseSystemPasswordChar = !hienMatKhau.Checked;
                matKhauMoi.UseSystemPasswordChar = !hienMatKhau.Checked;
                xacNhan.UseSystemPasswordChar = !hienMatKhau.Checked;
            };
            demNguoc.Tick += delegate { CapNhatNutGuiMa(); };
            FormClosing += delegate (object sender, FormClosingEventArgs e)
            {
                if (dangXuLy) e.Cancel = true;
            };
            DatCheDo("dang_ky");
        }

        public XacThucForm(string cheDo) : this()
        {
            DatCheDo(cheDo);
        }

        private void DatCheDo(string giaTri)
        {
            if (giaTri != "dang_ky" && giaTri != "xac_nhan" && giaTri != "khoi_phuc" && giaTri != "doi_mat_khau")
                throw new ArgumentException("Chế độ xác thực không hợp lệ.");
            cheDo = giaTri;
            bool dangKy = cheDo == "dang_ky", xacMinh = cheDo == "xac_nhan";
            bool khoiPhuc = cheDo == "khoi_phuc", doiMatKhau = cheDo == "doi_mat_khau";
            HienTruong(4, nhanTen, tenHienThi, dangKy);
            HienTruong(6, nhanMatKhauCu, matKhauCu, doiMatKhau);
            HienTruong(8, nhanMatKhauMoi, matKhauMoi, !xacMinh);
            HienTruong(10, nhanXacNhan, xacNhan, !xacMinh);
            HienTruong(12, nhanMa, maOtp, xacMinh || khoiPhuc);
            hienMatKhau.Visible = !xacMinh;
            noiDung.RowStyles[14].Height = xacMinh ? 0 : 30;
            guiMa.Visible = xacMinh || khoiPhuc;
            hanhDong.SetColumnSpan(chinh, xacMinh || khoiPhuc ? 1 : 2);
            email.ReadOnly = doiMatKhau;
            if (doiMatKhau) email.Text = HotelSession.CurrentAccount?.Email ?? "";
            tieuDe.Text = dangKy ? "Tạo tài khoản khách" : xacMinh ? "Xác nhận email" : khoiPhuc ? "Khôi phục mật khẩu" : "Đổi mật khẩu";
            Text = "HotelDesk | " + tieuDe.Text;
            huongDan.Text = dangKy ? "Dùng email thật để nhận mã xác nhận. Tài khoản tự đăng ký có quyền khách hàng."
                : xacMinh ? "Nhập mã trong email để hoàn tất đăng ký. Bạn có thể dán mã trực tiếp vào ô bên dưới."
                : khoiPhuc ? "Gửi mã tới email của bạn, sau đó nhập mã và mật khẩu mới để khôi phục tài khoản."
                : "Nhập mật khẩu hiện tại để xác thực. Sau khi đổi thành công, bạn cần đăng nhập lại.";
            nhanMatKhauMoi.Text = dangKy ? "Mật khẩu" : "Mật khẩu mới";
            chinh.Text = dangKy ? "Đăng ký" : xacMinh ? "Xác nhận email" : khoiPhuc ? "Đặt lại mật khẩu" : "Đổi mật khẩu";
            thongBao.Text = "";
            CapNhatNutGuiMa();
        }

        private void HienTruong(int hangNhan, Control nhan, Control oNhap, bool hien)
        {
            nhan.Visible = oNhap.Visible = hien;
            noiDung.RowStyles[hangNhan].Height = hien ? 22 : 0;
            noiDung.RowStyles[hangNhan + 1].Height = hien ? 46 : 0;
        }

        private void CapNhatNutGuiMa()
        {
            int conLai = Math.Max(0, (int)Math.Ceiling((guiLaiSau - DateTime.UtcNow).TotalSeconds));
            guiMa.Enabled = !dangXuLy && conLai == 0;
            guiMa.Text = conLai > 0 ? "Gửi lại sau " + conLai + " giây" : cheDo == "khoi_phuc" ? "Gửi mã khôi phục" : "Gửi lại mã";
            if (conLai == 0) demNguoc.Stop();
        }

        private async Task ThucHienAsync(bool chiGuiMa)
        {
            if (dangXuLy || (chiGuiMa && DateTime.UtcNow < guiLaiSau)) return;
            if (!chiGuiMa && cheDo != "xac_nhan" && matKhauMoi.Text != xacNhan.Text)
            {
                BaoKetQua("Mật khẩu xác nhận chưa trùng khớp.", true);
                xacNhan.Focus();
                return;
            }
            dangXuLy = true;
            chinh.Enabled = guiMa.Enabled = dong.Enabled = false;
            noiDung.UseWaitCursor = true;
            BaoKetQua("Đang xử lý yêu cầu, vui lòng chờ...", false);
            // Khóa các đầu vào để dữ liệu không thay đổi trong lúc gửi.
            foreach (Control oNhap in new Control[] { email, tenHienThi, matKhauCu, matKhauMoi, xacNhan, maOtp }) oNhap.Enabled = false;
            try
            {
                using (var dichVu = new DichVuXacThuc())
                {
                    if (chiGuiMa)
                    {
                        if (cheDo == "khoi_phuc") await dichVu.GuiMaKhoiPhucAsync(email.Text);
                        else await dichVu.GuiLaiMaDangKyAsync(email.Text);
                        BatDauDemNguoc();
                        BaoKetQua("Nếu email phù hợp với yêu cầu, mã đã được gửi. Kiểm tra cả thư mục thư rác.", false);
                    }
                    else if (cheDo == "dang_ky")
                    {
                        bool canNhapMa = await dichVu.DangKyAsync(email.Text, tenHienThi.Text, matKhauMoi.Text);
                        matKhauMoi.Clear(); xacNhan.Clear();
                        if (canNhapMa)
                        {
                            DatCheDo("xac_nhan");
                            BatDauDemNguoc();
                            BaoKetQua("Đã tiếp nhận đăng ký. Nhập mã nhận được trong email để xác nhận tài khoản.", false);
                        }
                        else BaoKetQua("Tài khoản đã được xác nhận tự động theo cấu hình hệ thống. Đóng cửa sổ và đăng nhập.", false);
                    }
                    else if (cheDo == "xac_nhan")
                    {
                        await dichVu.XacNhanDangKyAsync(email.Text, maOtp.Text);
                        maOtp.Clear();
                        BaoKetQua("Xác nhận email thành công. Đóng cửa sổ này và đăng nhập bằng tài khoản vừa tạo.", false);
                    }
                    else if (cheDo == "khoi_phuc")
                    {
                        await dichVu.DatLaiMatKhauAsync(email.Text, maOtp.Text, matKhauMoi.Text);
                        maOtp.Clear(); matKhauMoi.Clear(); xacNhan.Clear();
                        BaoKetQua("Đã đặt lại mật khẩu. Đóng cửa sổ và đăng nhập bằng mật khẩu mới.", false);
                    }
                    else
                    {
                        await dichVu.DoiMatKhauAsync(email.Text, matKhauCu.Text, matKhauMoi.Text);
                        DaDoiMatKhau = true;
                        matKhauCu.Clear(); matKhauMoi.Clear(); xacNhan.Clear();
                        BaoKetQua("Đổi mật khẩu thành công. Đóng cửa sổ này để đăng nhập lại.", false);
                    }
                }
            }
            catch (Exception ex)
            {
                BaoKetQua(ex.Message, true);
            }
            finally
            {
                dangXuLy = false;
                noiDung.UseWaitCursor = false;
                foreach (Control oNhap in new Control[] { email, tenHienThi, matKhauCu, matKhauMoi, xacNhan, maOtp }) oNhap.Enabled = true;
                chinh.Enabled = !DaDoiMatKhau;
                dong.Enabled = true;
                CapNhatNutGuiMa();
            }
        }

        private void BatDauDemNguoc()
        {
            guiLaiSau = DateTime.UtcNow.AddSeconds(60);
            demNguoc.Start();
        }

        private void BaoKetQua(string noiDungThongBao, bool loi)
        {
            thongBao.Text = noiDungThongBao;
            thongBao.ForeColor = loi ? Color.FromArgb(175, 45, 45) : Color.FromArgb(0, 103, 184);
            if (loi) thongBao.Focus();
        }
    }
}
