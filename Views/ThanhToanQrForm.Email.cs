using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan
{
    public partial class ThanhToanQrForm
    {
        private Timer dongHoEmail;
        private EmailThanhToan thongTinEmail;
        private string maYeuCauEmail;
        private string loiThaoTacEmail;
        private int phienNhapEmail, phienDocEmail;
        private bool dangDocEmail, dangThaoTacEmail, canDocEmail, emailDaSua, dienEmailNoiBo, emailDaDong;

        private void KhoiTaoEmail()
        {
            dongHoEmail = new Timer { Interval = 15000 };
            dongHoEmail.Tick += async delegate { await DocEmailAsync(); };
            txtEmailNhan.TextChanged += delegate
            {
                if (dienEmailNoiBo) return;
                phienNhapEmail++;
                emailDaSua = true;
                CapNhatNutEmail();
            };
            btnLuuEmail.Click += async delegate { await LuuEmailAsync(); };
            btnGuiLaiEmail.Click += async delegate { await GuiLaiEmailAsync(); };
            FormClosed += delegate { HuyEmail(); };
            CapNhatNutEmail();
        }

        private bool EmailConHieuLuc(string id)
        {
            return !IsDisposed && !Disposing && !emailDaDong && PhienHopLe
                && !string.IsNullOrEmpty(id) && id == yeuCau?.Id && id == maYeuCauEmail;
        }

        private bool EmailDaChot => thongTinEmail != null && (thongTinEmail.TrangThai == "cho_gui"
            || thongTinEmail.TrangThai == "dang_gui" || thongTinEmail.TrangThai == "da_gui"
            || thongTinEmail.TrangThai == "loi" || thongTinEmail.TrangThai == "can_kiem_tra");

        private void DongBoEmailTheoYeuCau()
        {
            if (emailDaDong || IsDisposed) return;
            string id = yeuCau?.Id;
            if (maYeuCauEmail != id)
            {
                maYeuCauEmail = id;
                thongTinEmail = null;
                loiThaoTacEmail = null;
                emailDaSua = false;
                phienDocEmail++;
                phienNhapEmail++;
                DienEmail("");
                lblEmailTrangThai.Text = id == null ? "Chọn yêu cầu thanh toán để lưu email nhận xác nhận."
                    : "Đang tải thông tin email...";
            }
            CapNhatNutEmail();
            if (!EmailConHieuLuc(id)) { dongHoEmail?.Stop(); return; }
            // Đọc riêng trạng thái thư; lỗi email không được làm thay đổi QR hoặc xác nhận tiền.
            _ = DocEmailAsync();
        }

        private async Task DocEmailAsync()
        {
            string id = maYeuCauEmail;
            if (!EmailConHieuLuc(id)) return;
            if (dangDocEmail || dangThaoTacEmail) { canDocEmail = true; return; }
            dangDocEmail = true;
            int phienDoc = phienDocEmail;
            try
            {
                var ketQua = await DichVuThanhToan.DocEmailAsync(id);
                if (!EmailConHieuLuc(id) || phienDoc != phienDocEmail) return;
                HienEmail(ketQua);
            }
            catch (Exception ex)
            {
                if (!EmailConHieuLuc(id) || phienDoc != phienDocEmail) return;
                lblEmailTrangThai.Text = "Chưa tải được trạng thái email. " + ex.Message;
                dongHoEmail.Start();
            }
            finally
            {
                dangDocEmail = false;
                if (!emailDaDong && !IsDisposed)
                {
                    CapNhatNutEmail();
                    if (canDocEmail && !dangThaoTacEmail)
                    {
                        canDocEmail = false;
                        _ = DocEmailAsync();
                    }
                }
            }
        }

        private void HienEmail(EmailThanhToan ketQua)
        {
            if (ketQua == null || !string.Equals(ketQua.YeuCauId, maYeuCauEmail, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Chưa nhận được trạng thái email của yêu cầu hiện tại.");
            thongTinEmail = ketQua;
            // Một client khác có thể đã chốt người nhận. Luôn hiển thị địa chỉ thực sự được server dùng.
            if (!emailDaSua || EmailDaChot)
            {
                DienEmail(ketQua.EmailNhan ?? "");
                emailDaSua = false;
            }
            if (ketQua.TrangThai == "da_gui") loiThaoTacEmail = null;
            lblEmailTrangThai.Text = ketQua.ThongBao ?? "Chưa có thông tin gửi email.";
            if (!string.IsNullOrEmpty(loiThaoTacEmail)) lblEmailTrangThai.Text += " " + loiThaoTacEmail;
            bool canTheoDoi = ketQua.TrangThai == "cho_gui" || ketQua.TrangThai == "dang_gui"
                || (ketQua.TrangThai == "loi" && ketQua.SoLanThu < 5);
            dongHoEmail.Enabled = canTheoDoi;
            CapNhatNutEmail();
        }

        private void DienEmail(string email)
        {
            dienEmailNoiBo = true;
            try { txtEmailNhan.Text = email; }
            finally { dienEmailNoiBo = false; }
        }

        private async Task LuuEmailAsync()
        {
            string id = maYeuCauEmail;
            if (!EmailConHieuLuc(id) || dangThaoTacEmail || EmailDaChot) return;
            string email;
            try { email = DichVuThanhToan.KiemTraEmail(txtEmailNhan.Text); }
            catch (ArgumentException ex) { lblEmailTrangThai.Text = ex.Message; txtEmailNhan.Focus(); return; }
            string noiDung = email == "" ? "Xóa email đã nhập? Yêu cầu này sẽ không nhận thư xác nhận."
                : "Lưu địa chỉ nhận: " + email + "\r\n\r\nSau khi xác nhận thanh toán, hệ thống sẽ gửi thông tin phòng, ngày lưu trú và số tiền đến địa chỉ này. Kiểm tra đúng email của khách trước khi lưu.";
            if (MessageBox.Show(this, noiDung, "Email xác nhận thanh toán",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            dangThaoTacEmail = true;
            loiThaoTacEmail = null;
            phienDocEmail++;
            int phienNhap = phienNhapEmail;
            CapNhatNutEmail();
            try
            {
                var ketQua = await DichVuThanhToan.LuuEmailAsync(id, email);
                if (!EmailConHieuLuc(id)) return;
                if (phienNhap == phienNhapEmail) emailDaSua = false;
                HienEmail(ketQua);
            }
            catch (Exception ex)
            {
                if (EmailConHieuLuc(id))
                {
                    loiThaoTacEmail = ex.Message + " Tải lại để kiểm tra trước khi lưu tiếp.";
                    lblEmailTrangThai.Text = loiThaoTacEmail;
                }
            }
            finally
            {
                dangThaoTacEmail = false;
                if (!emailDaDong && !IsDisposed)
                {
                    CapNhatNutEmail();
                    canDocEmail = false;
                    await DocEmailAsync();
                }
            }
        }

        private async Task GuiLaiEmailAsync()
        {
            string id = maYeuCauEmail;
            if (!EmailConHieuLuc(id) || dangThaoTacEmail || thongTinEmail?.CoTheGuiLai != true) return;
            bool xacNhanGuiLai = thongTinEmail.TrangThai == "can_kiem_tra";
            if (xacNhanGuiLai && MessageBox.Show(this,
                "Lần gửi trước chưa rõ kết quả. Hãy kiểm tra Hộp thư đến và Thư rác của khách.\r\n\r\nNếu thư đã được nhận, gửi lại có thể tạo thư trùng. Bạn vẫn muốn gửi lại?",
                "Kiểm tra trước khi gửi lại", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            dangThaoTacEmail = true;
            loiThaoTacEmail = null;
            phienDocEmail++;
            CapNhatNutEmail();
            try
            {
                if (thongTinEmail.TrangThai != "cho_gui")
                {
                    var ketQua = await DichVuThanhToan.YeuCauGuiLaiEmailAsync(id, xacNhanGuiLai);
                    if (!EmailConHieuLuc(id)) return;
                    HienEmail(ketQua);
                }
                if (!EmailConHieuLuc(id)) return;
                lblEmailTrangThai.Text = "Đang yêu cầu dịch vụ kiểm tra hàng đợi email...";
                await DichVuThanhToan.ThuGuiEmailAsync(id);
            }
            catch (Exception ex)
            {
                if (EmailConHieuLuc(id))
                {
                    loiThaoTacEmail = ex.Message + " Hãy kiểm tra trạng thái trước khi thử tiếp.";
                    lblEmailTrangThai.Text = loiThaoTacEmail;
                }
            }
            finally
            {
                dangThaoTacEmail = false;
                if (!emailDaDong && !IsDisposed)
                {
                    CapNhatNutEmail();
                    canDocEmail = false;
                    await DocEmailAsync();
                }
            }
        }

        private void CapNhatNutEmail()
        {
            if (IsDisposed || txtEmailNhan.IsDisposed) return;
            bool coYeuCau = EmailConHieuLuc(maYeuCauEmail);
            bool choThaoTac = coYeuCau && !dangThaoTacEmail;
            bool yeuCauConNhanEmail = yeuCau?.TrangThai == "cho_thanh_toan" || DaThanhToan;
            txtEmailNhan.Enabled = choThaoTac;
            txtEmailNhan.ReadOnly = EmailDaChot || !yeuCauConNhanEmail;
            btnLuuEmail.Enabled = choThaoTac && !EmailDaChot && yeuCauConNhanEmail;
            btnGuiLaiEmail.Enabled = choThaoTac && thongTinEmail?.CoTheGuiLai == true;
            btnGuiLaiEmail.Text = thongTinEmail?.TrangThai == "loi" || thongTinEmail?.TrangThai == "can_kiem_tra"
                ? "Gửi lại" : "Gửi";
        }

        private void HuyEmail()
        {
            if (emailDaDong) return;
            emailDaDong = true;
            dongHoEmail?.Stop();
            dongHoEmail?.Dispose();
            phienDocEmail++;
        }
    }
}
