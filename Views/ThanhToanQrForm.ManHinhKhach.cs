using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class ThanhToanQrForm
    {
        private ManHinhKhachQrForm manHinhKhach;

        private void BatTatManHinhKhach()
        {
            if (!PhienHopLe) return;
            if (manHinhKhach != null && !manHinhKhach.IsDisposed)
            {
                DongManHinhKhach();
                return;
            }

            manHinhKhach = new ManHinhKhachQrForm();
            manHinhKhach.FormClosed += ManHinhKhachDaDong;
            SystemEvents.DisplaySettingsChanged += CauHinhManHinhThayDoi;
            try
            {
                DatViTriManHinhKhach();
                DongBoManHinhKhach();
                if (manHinhKhach == null) return;
                manHinhKhach.Show(this);
                CapNhatNutManHinhKhach();
            }
            catch
            {
                DongManHinhKhach();
                lblKetNoi.Text = "Chưa mở được màn hình khách. Kiểm tra màn hình và thử lại.";
            }
        }

        private void DatViTriManHinhKhach()
        {
            if (manHinhKhach == null || manHinhKhach.IsDisposed) return;
            var manHinhLeTan = Screen.FromControl(this);
            var manHinhConLai = Array.Find(Screen.AllScreens,
                manHinh => manHinh.DeviceName != manHinhLeTan.DeviceName);
            bool xemThu = manHinhConLai == null;

            manHinhKhach.SuspendLayout();
            try
            {
                manHinhKhach.WindowState = FormWindowState.Normal;
                manHinhKhach.StartPosition = FormStartPosition.Manual;
                manHinhKhach.LaBanXemThu = xemThu;
                manHinhKhach.FormBorderStyle = xemThu ? FormBorderStyle.Sizable : FormBorderStyle.None;
                manHinhKhach.ShowInTaskbar = xemThu;
                manHinhKhach.MaximizeBox = xemThu;
                manHinhKhach.MinimizeBox = false;
                if (xemThu)
                {
                    var vungLamViec = manHinhLeTan.WorkingArea;
                    manHinhKhach.MinimumSize = new Size(Math.Min(760, vungLamViec.Width), Math.Min(560, vungLamViec.Height));
                    int rong = Math.Min(1000, vungLamViec.Width);
                    int cao = Math.Min(740, vungLamViec.Height);
                    manHinhKhach.Bounds = new Rectangle(vungLamViec.Left + (vungLamViec.Width - rong) / 2,
                        vungLamViec.Top + (vungLamViec.Height - cao) / 2, rong, cao);
                }
                else
                {
                    manHinhKhach.MinimumSize = Size.Empty;
                    manHinhKhach.Bounds = manHinhConLai.Bounds;
                }
            }
            finally { manHinhKhach.ResumeLayout(true); }
        }

        private void CauHinhManHinhThayDoi(object sender, EventArgs e)
        {
            // SystemEvents có thể gọi từ luồng khác; cập nhật Form trên luồng giao diện.
            DangLenGiaoDien(() =>
            {
                if (!PhienHopLe) { DongManHinhKhach(); return; }
                DatViTriManHinhKhach();
                DongBoManHinhKhach();
            });
        }

        private void DongBoManHinhKhach()
        {
            if (manHinhKhach == null || manHinhKhach.IsDisposed) return;
            if (!PhienHopLe) { DongManHinhKhach(); return; }
            // Chỉ phản chiếu QR còn dùng được trên cửa sổ lễ tân, không tạo giao dịch mới.
            bool choPhepQuet = yeuCau?.TrangThai == "cho_thanh_toan" && anhQr.Image != null
                && coDuLieuThoiGian && hetHanLuc - gioMayChu - thoiGianDaQua.Elapsed > TimeSpan.Zero;
            manHinhKhach.HienThi(yeuCau, choPhepQuet, lblHetHan.Text);
        }

        private void ManHinhKhachDaDong(object sender, FormClosedEventArgs e)
        {
            if (!ReferenceEquals(sender, manHinhKhach)) return;
            SystemEvents.DisplaySettingsChanged -= CauHinhManHinhThayDoi;
            manHinhKhach = null;
            CapNhatNutManHinhKhach();
        }

        private void DongManHinhKhach()
        {
            SystemEvents.DisplaySettingsChanged -= CauHinhManHinhThayDoi;
            var cuaSoCu = manHinhKhach;
            manHinhKhach = null;
            if (cuaSoCu != null)
            {
                cuaSoCu.FormClosed -= ManHinhKhachDaDong;
                cuaSoCu.Close();
                cuaSoCu.Dispose();
            }
            CapNhatNutManHinhKhach();
        }

        private void CapNhatNutManHinhKhach()
        {
            if (IsDisposed || btnManHinhKhach.IsDisposed) return;
            btnManHinhKhach.Text = manHinhKhach == null ? "Màn hình khách" : "Ẩn màn hình khách";
            btnManHinhKhach.Enabled = PhienHopLe;
        }
    }
}
