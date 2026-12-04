using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Guna.UI2.WinForms;
using HotelData;
using ChuuongTrinhQuanLyKhachSan.UI;

namespace ChuuongTrinhQuanLyKhachSan.Views.Controls
{
    public partial class RoomsControl : UserControl
    {
        private List<Room> rooms = new List<Room>();
        private readonly CloudScreen cloud;
        private readonly ComboBox statusFilter = new ComboBox { Name = "statusFilter" };
        private readonly ComboBox roomSort = new ComboBox { Name = "roomSort" };
        private readonly Guna2Button editRoom = UiTheme.Button("Sửa");
        private readonly Guna2Button deleteRoom = UiTheme.Button("Xóa");
        private readonly Guna2Button cleaning = UiTheme.Button("Đánh dấu cần dọn");
        private readonly Guna2Button cancelEdit = UiTheme.Button("Hủy sửa");
        private int editingRoomId;
        private bool loaded;
        private bool writing;

        private Room SelectedRoom => DataGridView1.CurrentRow?.DataBoundItem as Room;
        private bool IsAdmin => HotelSession.CurrentAccount?.IsAdmin == true;

        public RoomsControl()
        {
            InitializeComponent();
            UiTheme.StyleGrid(DataGridView1);
            DataGridView1.DataBindingComplete += delegate
            {
                foreach (DataGridViewColumn column in DataGridView1.Columns)
                {
                    column.Visible = column.DataPropertyName != nameof(Room.Id);
                    column.MinimumWidth = column.DataPropertyName == nameof(Room.Price) ? 88 : 62;
                }
            };
            SetUpRoomActions();
            cloud = new CloudScreen(this, "ROOMS_CHANGED", LoadRoomsAsync, ClearRooms);
            refreshButton.Click += async delegate { await cloud.RefreshAsync(); };
            txtRoomSearch.TextChanged += delegate { ApplyFilter(); };
            statusFilter.SelectedIndexChanged += delegate { ApplyFilter(); };
            roomSort.SelectedIndexChanged += delegate { ApplyFilter(); };
            DataGridView1.CurrentCellChanged += delegate { UpdateActions(); };
            cancelEdit.Click += delegate { ClearInputs(); };
            editRoom.Click += delegate { BeginEdit(); };
            deleteRoom.Click += async delegate { await DeleteSelectedRoomAsync(); };
            cleaning.Click += async delegate
            {
                var room = SelectedRoom;
                if (room == null || room.IsOccupied) return;
                await WriteRoomAsync(cleaning, () => RoomService.SetCleaningAsync(room.Id, !room.NeedsCleaning));
            };
            UpdateActions();
        }

        private void SetUpRoomActions()
        {
            roomsToolbar.RowCount = 2;
            roomsToolbar.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            roomsContent.RowStyles[0].Height = 83;
            statusFilter.Items.AddRange(new object[] { "Tất cả trạng thái", Room.Ready, Room.Occupied, Room.NeedsCleaningText });
            roomSort.Items.AddRange(new object[] { "Số phòng A–Z", "Giá thấp trước", "Giá cao trước", "Loại phòng A–Z" });
            foreach (var picker in new[] { statusFilter, roomSort })
            {
                picker.DropDownStyle = ComboBoxStyle.DropDownList;
                picker.Dock = DockStyle.Fill;
                picker.SelectedIndex = 0;
            }
            statusFilter.AccessibleName = "Lọc theo trạng thái";
            roomSort.AccessibleName = "Sắp xếp phòng";
            roomsToolbar.Controls.Add(statusFilter, 0, 1);
            roomsToolbar.Controls.Add(roomSort, 1, 1);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
            editRoom.Width = deleteRoom.Width = 60;
            cleaning.Width = 162;
            actions.Controls.AddRange(new Control[] { editRoom, deleteRoom, cleaning });
            roomsContent.RowCount = 3;
            roomsContent.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            roomsContent.Controls.Add(actions, 0, 2);
            cancelEdit.Dock = DockStyle.Fill;
            cancelEdit.Margin = Padding.Empty;
            newRoomFields.RowCount = 7;
            newRoomFields.RowStyles[5] = new RowStyle(SizeType.Absolute, 42);
            newRoomFields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            newRoomFields.SetRow(roomTip, 6);
            newRoomFields.Controls.Add(cancelEdit, 0, 5);
            roomTip.Text = "Phòng mới có trạng thái Sẵn sàng.";
        }

        private async Task LoadRoomsAsync()
        {
            var result = await RoomService.GetRoomsAsync();
            if (IsDisposed || HotelSession.CurrentAccount == null)
                return;
            rooms = result;
            loaded = true;
            ApplyFilter();
        }

        private void ClearRooms()
        {
            rooms.Clear();
            loaded = false;
            DataGridView1.DataSource = null;
            UpdateActions();
        }

        private void ApplyFilter()
        {
            string term = txtRoomSearch.Text.Trim();
            int? selectedId = SelectedRoom?.Id;
            var filtered = rooms.Where(room =>
                (statusFilter.SelectedIndex <= 0 || room.RoomStatus == statusFilter.Text)
                && (room.Number + " " + room.Type + " " + room.Bed).IndexOf(term, StringComparison.CurrentCultureIgnoreCase) >= 0);
            switch (roomSort.SelectedIndex)
            {
                case 1: filtered = filtered.OrderBy(room => room.Price).ThenBy(room => room.Number); break;
                case 2: filtered = filtered.OrderByDescending(room => room.Price).ThenBy(room => room.Number); break;
                case 3: filtered = filtered.OrderBy(room => room.Type).ThenBy(room => room.Number); break;
                default: filtered = filtered.OrderBy(room => room.Number); break;
            }
            var shown = filtered.ToList();
            DataGridView1.DataSource = shown;
            int selectedIndex = shown.FindIndex(room => room.Id == selectedId);
            DataGridView1.CurrentCell = selectedIndex < 0 ? null : DataGridView1.Rows[selectedIndex].Cells[nameof(Room.Number)];
            roomsCardHint.Text = "Tìm theo số phòng, loại hoặc giường · " + shown.Count + " / " + rooms.Count + " phòng";
            UpdateActions();
        }

        private void UpdateActions()
        {
            var room = SelectedRoom;
            bool canManage = loaded && !writing && IsAdmin;
            newRoomCard.Visible = editRoom.Visible = deleteRoom.Visible = IsAdmin;
            bodyLayout.ColumnStyles[1].Width = IsAdmin ? 34 : 0;
            btnAddRoom.Enabled = canManage;
            editRoom.Enabled = canManage && room != null;
            deleteRoom.Enabled = canManage && room != null && !room.IsOccupied;
            cancelEdit.Visible = editingRoomId > 0;
            cancelEdit.Enabled = !writing;
            roomTip.Visible = editingRoomId == 0;
            cleaning.Enabled = loaded && !writing && HotelSession.CurrentAccount?.LaNhanVien == true && room != null && !room.IsOccupied;
            cleaning.Text = room?.NeedsCleaning == true ? "Đánh dấu đã dọn" : "Đánh dấu cần dọn";
        }

        private async void RoomsControl_Load(object sender, EventArgs e)
        {
            await cloud.RefreshAsync();
        }

        private async void btnAddRoom_Click(object sender, EventArgs e)
        {
            string number = txtRoomNo.Text.Trim();
            string type = txtRoomType.Text.Trim();
            string bed = txtBed.Text.Trim();
            if (number.Length == 0 || number.Length > 50 || type.Length == 0 || type.Length > 100 || bed.Length == 0 || bed.Length > 100
                || !long.TryParse(txtPrice.Text, out long price) || price < 0)
            {
                pageStatus.Text = "Điền đầy đủ thông tin phòng và giá là số nguyên không âm.";
                return;
            }
            if (rooms.Any(room => room.Id != editingRoomId && room.Number == number))
            {
                pageStatus.Text = "Số phòng đã tồn tại.";
                return;
            }

            var details = new Room
            {
                Id = editingRoomId,
                Number = number,
                Type = type,
                Bed = bed,
                Price = price
            };
            await WriteRoomAsync(btnAddRoom, async () =>
            {
                await RoomService.SaveRoomAsync(details);
                if (!IsDisposed) ClearInputs();
            });
        }

        private void BeginEdit()
        {
            var room = SelectedRoom;
            if (room == null) return;
            editingRoomId = room.Id;
            txtRoomNo.Text = room.Number;
            txtRoomType.Text = room.Type;
            txtBed.Text = room.Bed;
            txtPrice.Text = room.Price.ToString();
            newRoomCardTitle.Text = "Sửa phòng " + room.Number;
            btnAddRoom.Text = "Lưu thay đổi";
            UpdateActions();
            txtRoomNo.Focus();
        }

        private void ClearInputs()
        {
            editingRoomId = 0;
            txtRoomNo.Clear();
            txtRoomType.Clear();
            txtBed.Clear();
            txtPrice.Clear();
            newRoomCardTitle.Text = "Thêm phòng mới";
            btnAddRoom.Text = "+  Thêm phòng";
            UpdateActions();
        }

        private async Task DeleteSelectedRoomAsync()
        {
            var room = SelectedRoom;
            if (room == null || room.IsOccupied) return;
            if (MessageBox.Show(this, "Xóa phòng " + room.Number + " khỏi danh mục?", "Xóa phòng",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await WriteRoomAsync(deleteRoom, async () =>
            {
                await RoomService.DeleteRoomAsync(room.Id);
                if (!IsDisposed && editingRoomId == room.Id) ClearInputs();
            });
        }

        private async Task WriteRoomAsync(Control button, Func<Task> action)
        {
            if (writing || !loaded) return;
            writing = true;
            UpdateActions();
            try
            {
                await cloud.WriteAsync(button, async () =>
                {
                    await action();
                    if (!IsDisposed) await cloud.RefreshAsync();
                });
            }
            finally
            {
                writing = false;
                if (!IsDisposed) UpdateActions();
            }
        }
    }
}
