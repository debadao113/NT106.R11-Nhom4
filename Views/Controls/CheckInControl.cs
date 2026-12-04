using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using HotelData;
using ChuuongTrinhQuanLyKhachSan.UI;

namespace ChuuongTrinhQuanLyKhachSan.Views.Controls
{
    public partial class CheckInControl : UserControl
    {
        private List<Room> rooms = new List<Room>();
        private readonly CloudScreen cloud;
        public CheckInControl()
        {
            InitializeComponent();
            txtDob.Value = DateTime.Today;
            txtCheckin.Value = DateTime.Today;
            cloud = new CloudScreen(this, "ROOMS_CHANGED", LoadRoomsAsync, () =>
            {
                rooms.Clear();
                txtBed.Items.Clear();
                txtRoom.Items.Clear();
                txtRoomNo.Items.Clear();
                txtPrice.Clear();
            });
        }

        private async Task LoadRoomsAsync()
        {
            var result = await RoomService.GetRoomsAsync();
            if (IsDisposed || HotelSession.CurrentAccount == null)
                return;
            string selected = txtRoomNo.Text;
            rooms = result;
            FillChoices(txtBed, rooms.Select(room => room.Bed));
            FillChoices(txtRoom, rooms.Select(room => room.Type));
            FillRooms(selected);
        }

        private static void FillChoices(ComboBox filter, IEnumerable<string> values)
        {
            var items = values.Distinct().OrderBy(value => value).ToArray();
            if (filter.Items.Cast<string>().SequenceEqual(items)) return;
            var selected = filter.SelectedItem;
            filter.Items.Clear();
            filter.Items.AddRange(items);
            filter.SelectedItem = selected;
        }

        private void FillRooms(string selected)
        {
            txtRoomNo.Items.Clear();
            txtPrice.Clear();
            foreach (var room in rooms.Where(r => r.Bed == txtBed.Text && r.Type == txtRoom.Text && !r.IsOccupied && !r.NeedsCleaning))
                txtRoomNo.Items.Add(room.Number);
            if (txtRoomNo.Items.Contains(selected))
                txtRoomNo.SelectedItem = selected;
        }

        private async void CheckInControl_Load(object sender, EventArgs e)
        {
            await cloud.RefreshAsync();
        }

        private void RoomFilterChanged(object sender, EventArgs e)
        {
            FillRooms(txtRoomNo.Text);
        }

        private void txtRoomNo_SelectedIndexChanged(object sender, EventArgs e)
        {
            var room = rooms.FirstOrDefault(r => r.Number == txtRoomNo.Text);
            txtPrice.Text = room == null ? "" : room.Price.ToString();
        }

        private async void btnAlloteRoom_Click(object sender, EventArgs e)
        {
            long mobile;
            var room = rooms.FirstOrDefault(r => r.Number == txtRoomNo.Text);
            if (room == null || room.IsOccupied || room.NeedsCleaning || !long.TryParse(txtContact.Text, out mobile) || mobile <= 0)
            {
                MessageBox.Show("Chọn phòng trống và nhập số điện thoại hợp lệ.");
                return;
            }

            var customer = new CustomerRegistration
            {
                RoomId = room.Id,
                Name = txtName.Text,
                Phone = txtContact.Text.Trim(),
                Nationality = txtNationality.Text,
                Gender = txtGender.Text,
                BirthDate = txtDob.Value.ToString("yyyy-MM-dd"),
                IdentityDocument = txtIDProof.Text,
                Address = txtAddress.Text,
                CheckIn = txtCheckin.Value.ToString("yyyy-MM-dd")
            };
            await cloud.WriteAsync(btnAlloteRoom, async () =>
            {
                await HotelServices.RegisterCustomerAsync(customer);
                if (IsDisposed)
                    return;
                ClearInputs();
                MessageBox.Show("Đã đăng ký khách vào phòng " + room.Number + ".");
                await cloud.RefreshAsync();
            });
        }

        public void ClearInputs()
        {
            txtName.Clear();
            txtContact.Clear();
            txtNationality.Clear();
            txtGender.SelectedIndex = -1;
            txtDob.Value = DateTime.Today;
            txtIDProof.Clear();
            txtAddress.Clear();
            txtCheckin.Value = DateTime.Today;
            txtBed.SelectedIndex = -1;
            txtRoom.SelectedIndex = -1;
            txtRoomNo.Items.Clear();
            txtPrice.Clear();
        }

        private void CheckInControl_Leave(object sender, EventArgs e)
        {
            ClearInputs();
        }
    }
}
