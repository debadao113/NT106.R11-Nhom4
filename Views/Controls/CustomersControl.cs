using System;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;
using ChuuongTrinhQuanLyKhachSan.UI;

namespace ChuuongTrinhQuanLyKhachSan.Views.Controls
{
    public partial class CustomersControl : UserControl
    {
        private readonly CloudScreen cloud;
        private int version;
        public CustomersControl()
        {
            InitializeComponent();
            UiTheme.StyleGrid(guna2DataGridView1);
            guna2DataGridView1.ReadOnly = true;
            guna2DataGridView1.AllowUserToAddRows = false;
            txtSearchBy.SelectedIndex = 0;
            btnEditCustomer.Click += async delegate { await EditSelectedCustomerAsync(); };
            guna2DataGridView1.CellDoubleClick += async delegate (object sender, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0) await EditSelectedCustomerAsync();
            };
            cloud = new CloudScreen(this, "CUSTOMERS_CHANGED", LoadCustomersAsync, () => guna2DataGridView1.DataSource = null);
        }

        private async Task LoadCustomersAsync()
        {
            int selected = version;
            string status = txtSearchBy.SelectedIndex == 1 ? "active" : txtSearchBy.SelectedIndex == 2 ? "checkedout" : "all";
            var result = await HotelServices.GetCustomersAsync(status, txtNameFilter.Text.Trim());
            if (!IsDisposed && selected == version && HotelSession.CurrentAccount != null)
                guna2DataGridView1.DataSource = result;
        }

        private async void txtNameFilter_TextChanged(object sender, EventArgs e)
        {
            int request = ++version;
            await Task.Delay(300);
            if (!IsDisposed && request == version && cloud != null)
                await cloud.RefreshAsync();
        }

        private async void CustomersControl_Load(object sender, EventArgs e)
        {
            await cloud.RefreshAsync();
        }

        private async Task EditSelectedCustomerAsync()
        {
            var selected = guna2DataGridView1.CurrentRow?.DataBoundItem as CustomerRecord;
            if (selected == null)
            {
                MessageBox.Show("Vui lòng chọn một khách hàng trong danh sách để chỉnh sửa.");
                return;
            }
            using (var form = new SuaKhachHangForm(selected))
            {
                form.ShowDialog(FindForm());
                if (form.DaCapNhat && cloud != null)
                    await cloud.RefreshAsync();
            }
        }

        private async void txtSearchBy_SelectedIndexChanged(object sender, EventArgs e)
        {
            ++version;
            if (cloud != null)
                await cloud.RefreshAsync();
        }
    }
}
