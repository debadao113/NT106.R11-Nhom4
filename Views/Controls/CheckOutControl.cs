using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;
using ChuuongTrinhQuanLyKhachSan.UI;

namespace ChuuongTrinhQuanLyKhachSan.Views.Controls
{
    public partial class CheckOutControl : UserControl
    {
        private int id, searchVersion;
        private readonly CloudScreen cloud;
        public CheckOutControl()
        {
            InitializeComponent();
            if (System.ComponentModel.LicenseManager.UsageMode == System.ComponentModel.LicenseUsageMode.Designtime) return;
            UiTheme.StyleGrid(guna2DataGridView1);
            guna2DataGridView1.ReadOnly = true;
            guna2DataGridView1.AllowUserToAddRows = false;
            txtCheckOutDate.Value = DateTime.Today;
            cloud = new CloudScreen(this, "CUSTOMERS_CHANGED", LoadCustomersAsync, () =>
            {
                guna2DataGridView1.DataSource = null;
                ClearSelection();
            });
            btnThanhToanQr.Click += delegate
            {
                if (id <= 0 || HotelSession.CurrentAccount?.LaNhanVien != true) return;
                using (var thanhToan = new ThanhToanQrForm(id, txtCheckOutDate.Value.Date))
                    thanhToan.ShowDialog(this);
            };
            btnCauHinhQr.Click += delegate
            {
                if (HotelSession.CurrentAccount?.IsAdmin != true) return;
                using (var cauHinh = new CauHinhThanhToanForm()) cauHinh.ShowDialog(this);
            };
            btnDichVuHoaDon.Click += async delegate
            {
                if (id <= 0 || HotelSession.CurrentAccount?.LaNhanVien != true) return;
                using (var form = new ChuuongTrinhQuanLyKhachSan.Views.DichVuVaHoaDonForm(id, txtCheckOutDate.Value.Date))
                {
                    form.ShowDialog(this);
                    if (form.DaTraPhong)
                    {
                        ClearInputs();
                        if (cloud != null) await cloud.RefreshAsync();
                    }
                }
            };
            btnDanhMucDichVu.Click += delegate
            {
                if (HotelSession.CurrentAccount?.LaNhanVien != true) return;
                using (var form = new ChuuongTrinhQuanLyKhachSan.Views.DanhMucDichVuForm())
                    form.ShowDialog(this);
            };
            HotelSession.Authenticated += CapNhatQuyen;
            HotelSession.AuthenticationLost += CapNhatQuyen;
            VisibleChanged += delegate { CapNhatNutThanhToan(); };
            Disposed += delegate
            {
                HotelSession.Authenticated -= CapNhatQuyen;
                HotelSession.AuthenticationLost -= CapNhatQuyen;
            };
            CapNhatNutThanhToan();
        }

        private void CapNhatQuyen()
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke(new Action(() => { if (!IsDisposed) CapNhatNutThanhToan(); })); }
            catch (InvalidOperationException) { }
        }

        private void CapNhatNutThanhToan()
        {
            btnThanhToanQr.Enabled = btnDichVuHoaDon.Enabled = id > 0 && HotelSession.CurrentAccount?.LaNhanVien == true;
            btnDanhMucDichVu.Enabled = HotelSession.CurrentAccount?.LaNhanVien == true;
            btnCauHinhQr.Visible = HotelSession.CurrentAccount?.IsAdmin == true;
            btnCauHinhQr.Enabled = btnCauHinhQr.Visible;
        }

        private async Task LoadCustomersAsync()
        {
            int version = searchVersion;
            var result = await HotelServices.GetCustomersAsync("active", txtName.Text);
            if (IsDisposed || version != searchVersion || HotelSession.CurrentAccount == null)
                return;
            if (!result.Any(customer => customer.Id == id))
                ClearSelection();
            guna2DataGridView1.DataSource = result;
        }

        private async void CheckOutControl_Load(object sender, EventArgs e)
        {
            if (cloud != null) await cloud.RefreshAsync();
        }

        private async void txtName_TextChanged(object sender, EventArgs e)
        {
            int version = ++searchVersion;
            await Task.Delay(300);
            if (!IsDisposed && version == searchVersion && cloud != null)
                await cloud.RefreshAsync();
        }

        private void guna2DataGridView1_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
                return;
            var customer = guna2DataGridView1.Rows[e.RowIndex].DataBoundItem as CustomerRecord;
            if (customer == null)
                return;
            id = customer.Id;
            txtCName.Text = customer.Name;
            txtRoom.Text = customer.RoomNumber;
            CapNhatNutThanhToan();
        }

        private async void btnCheckOut_Click(object sender, EventArgs e)
        {
            if (id <= 0)
            {
                MessageBox.Show("Vui lòng chọn khách hàng cần trả phòng.");
                return;
            }

            if (MessageBox.Show("Xác nhận trả phòng cho khách đã chọn?", "Xác nhận", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK)
                return;
            int selected = id;
            string date = txtCheckOutDate.Value.ToString("yyyy-MM-dd");
            await cloud.WriteAsync(btnCheckOut, async () =>
            {
                await HotelServices.CheckoutAsync(selected, date);
                if (IsDisposed)
                    return;
                ClearInputs();
                MessageBox.Show("Đã trả phòng thành công.");
                await cloud.RefreshAsync();
            });
        }

        private void ClearSelection()
        {
            id = 0;
            txtCName.Clear();
            txtRoom.Clear();
            CapNhatNutThanhToan();
        }

        public void ClearInputs()
        {
            ClearSelection();
            txtName.Clear();
            txtCheckOutDate.Value = DateTime.Today;
        }

        private void CheckOutControl_Leave(object sender, EventArgs e)
        {
            ClearInputs();
        }
    }
}
