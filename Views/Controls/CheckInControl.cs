using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using ChuuongTrinhQuanLyKhachSan.UI;
using Guna.UI2.WinForms;
using HotelData;

namespace ChuuongTrinhQuanLyKhachSan.Views.Controls
{
    public partial class CheckInControl : UserControl
    {
        private const string IsoDate = "yyyy-MM-dd";
        private List<Room> rooms = new List<Room>();
        private readonly CloudScreen cloud;
        private readonly Guna2TextBox bookingCode = new Guna2TextBox
        {
            Name = "bookingCode",
            AccessibleName = "Mã đặt phòng online",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 8, 0),
            MaxLength = 32,
            BorderRadius = 7,
            PlaceholderText = "Ví dụ: DH102"
        };
        private readonly Guna2Button findBooking = UiTheme.Button("Tìm đơn");
        private CheckInBooking booking;
        private DateTime bookingArrival;
        private DateTime bookingDeparture;
        private static DateTime HotelToday => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "SE Asia Standard Time").Date;
        private Room SelectedRoom => rooms.FirstOrDefault(room => room.Number == txtRoomNo.SelectedItem as string);

        public CheckInControl()
        {
            InitializeComponent();
            SetUpBookingLookup();
            txtDob.Value = txtCheckin.Value = HotelToday;
            txtDob.Enabled = false;
            txtDobCaption.CheckedChanged += delegate { txtDob.Enabled = txtDobCaption.Checked; };
            findBooking.Click += async delegate { await FindBookingAsync(); };
            cloud = new CloudScreen(this, "ROOMS_CHANGED", LoadRoomsAsync, () =>
            {
                rooms.Clear();
                txtBed.Items.Clear();
                txtRoom.Items.Clear();
                txtRoomNo.Items.Clear();
                txtPrice.Clear();
                if (HotelSession.CurrentAccount == null) ClearInputs();
            });
        }

        private void SetUpBookingLookup()
        {
            guestFields.RowStyles[5] = new RowStyle(SizeType.Absolute, 58);
            guestFields.RowCount = 7;
            guestFields.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var lookup = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
            lookup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            lookup.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
            lookup.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            lookup.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            lookup.Controls.Add(UiTheme.Label("Mã đặt phòng online (nếu có)", 9), 0, 0);
            lookup.Controls.Add(bookingCode, 0, 1);
            findBooking.Name = "findBooking";
            findBooking.Dock = DockStyle.Fill;
            findBooking.Margin = Padding.Empty;
            lookup.Controls.Add(findBooking, 1, 1);
            guestFields.Controls.Add(lookup, 0, 5);
            guestFields.SetColumnSpan(lookup, 2);
        }

        private async Task LoadRoomsAsync()
        {
            var result = await RoomService.GetRoomsAsync();
            if (IsDisposed || HotelSession.CurrentAccount == null) return;
            int? selectedId = SelectedRoom?.Id;
            rooms = result;
            FillChoices(txtBed, rooms.Select(room => room.Bed));
            FillChoices(txtRoom, rooms.Select(room => room.Type));
            if (booking != null) SetBookingRoomDetails();
            FillRooms(selectedId);
        }

        private static void FillChoices(ComboBox filter, IEnumerable<string> values)
        {
            var items = new[] { "Tất cả" }.Concat(values.Distinct().OrderBy(value => value)).ToArray();
            if (filter.Items.Cast<string>().SequenceEqual(items)) return;
            var selected = filter.SelectedItem;
            filter.Items.Clear();
            filter.Items.AddRange(items);
            filter.SelectedIndex = Math.Max(0, filter.Items.IndexOf(selected ?? ""));
        }

        private void FillRooms(int? selectedId)
        {
            var available = rooms.Where(room => !room.IsOccupied && !room.NeedsCleaning);
            if (booking != null)
            {
                selectedId = booking.RoomId;
                available = available.Where(room => room.Id == booking.RoomId);
            }
            else
            {
                if (txtBed.SelectedIndex > 0) available = available.Where(room => room.Bed == txtBed.Text);
                if (txtRoom.SelectedIndex > 0) available = available.Where(room => room.Type == txtRoom.Text);
            }

            var options = available.OrderBy(room => room.Number).ToList();
            txtPrice.Clear();
            txtRoomNo.Items.Clear();
            txtRoomNo.Items.AddRange(options.Select(room => room.Number).ToArray());
            txtRoomNo.SelectedItem = options.FirstOrDefault(room => room.Id == selectedId)?.Number;
            var previous = rooms.FirstOrDefault(room => room.Id == selectedId);
            if (previous?.IsOccupied == true)
                stayCardHint.Text = "Phòng " + previous.Number + " đã có khách.";
            else if (previous?.NeedsCleaning == true)
                stayCardHint.Text = "Phòng " + previous.Number + " cần dọn.";
            else if (booking != null)
                stayCardHint.Text = options.Count == 0 ? "Phòng của đơn chưa sẵn sàng."
                    : $"Đơn đặt từ {bookingArrival:dd/MM} đến {bookingDeparture:dd/MM}.";
            else
                stayCardHint.Text = options.Count == 0 ? "Không có phòng sẵn sàng phù hợp." : "Chọn một phòng sẵn sàng.";
        }

        private async void CheckInControl_Load(object sender, EventArgs e)
        {
            await cloud.RefreshAsync();
        }

        private void RoomFilterChanged(object sender, EventArgs e)
        {
            FillRooms(SelectedRoom?.Id);
        }

        private void txtRoomNo_SelectedIndexChanged(object sender, EventArgs e)
        {
            var room = SelectedRoom;
            txtPrice.Text = room == null ? "" : UiTheme.Money(booking?.NightlyPrice ?? room.Price);
        }

        private async Task FindBookingAsync()
        {
            if (booking != null)
            {
                ClearInputs();
                return;
            }

            string code = bookingCode.Text.Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                ShowInputError(bookingCode, "Nhập mã đặt phòng online.");
                return;
            }

            await WithInputsLockedAsync(findBooking, async () =>
            {
                var result = await HotelServices.GetCheckInBookingAsync(code);
                if (IsDisposed) return;
                if (result == null) throw new InvalidOperationException("Không tìm thấy mã đặt phòng.");
                bookingArrival = DateTime.ParseExact(result.ArrivalDate, IsoDate, CultureInfo.InvariantCulture);
                bookingDeparture = DateTime.ParseExact(result.DepartureDate, IsoDate, CultureInfo.InvariantCulture);
                ClearInputs();
                booking = result;
                bookingCode.Text = result.Code;
                txtName.Text = result.Name;
                txtContact.Text = result.Phone;
                txtCheckin.Value = bookingArrival > HotelToday ? bookingArrival : HotelToday;
                SetBookingRoomDetails();
                FillRooms(result.RoomId);
            });
        }

        private void SetBookingRoomDetails()
        {
            var room = rooms.FirstOrDefault(item => item.Id == booking.RoomId);
            if (room == null) return;
            txtBed.SelectedItem = room.Bed;
            txtRoom.SelectedItem = room.Type;
        }

        private async void btnAlloteRoom_Click(object sender, EventArgs e)
        {
            var room = SelectedRoom;
            DateTime checkIn = txtCheckin.Value.Date;
            DateTime? birthDate = txtDobCaption.Checked ? (DateTime?)txtDob.Value.Date : null;
            string name = txtName.Text.Trim();
            string phone = txtContact.Text.Trim();
            string id = txtIDProof.Text.Trim();
            if (room == null || room.IsOccupied || room.NeedsCleaning)
            {
                ShowInputError(txtRoomNo, "Chọn phòng sẵn sàng trước khi nhận khách.");
                return;
            }
            if (name.Length == 0)
            {
                ShowInputError(txtName, "Nhập họ tên khách.");
                return;
            }
            if (!Regex.IsMatch(phone, @"\A\+?[0-9]{6,20}\z"))
            {
                ShowInputError(txtContact, "Số điện thoại cần 6–20 chữ số, có thể bắt đầu bằng dấu +.");
                return;
            }
            if (id.Length == 0)
            {
                ShowInputError(txtIDProof, "Nhập số CCCD hoặc hộ chiếu.");
                return;
            }
            if (checkIn > HotelToday)
            {
                ShowInputError(txtCheckin, "Ngày nhận phòng không được sau hôm nay.");
                return;
            }
            if (birthDate > checkIn)
            {
                ShowInputError(txtDob, "Ngày sinh không được sau ngày nhận phòng.");
                return;
            }
            if (booking != null && (checkIn < bookingArrival || checkIn >= bookingDeparture))
            {
                ShowInputError(bookingCode, "Hôm nay nằm ngoài thời gian của đơn đặt phòng.");
                return;
            }

            long nightlyPrice = booking?.NightlyPrice ?? room.Price;
            var customer = new CheckInRequest
            {
                RoomId = room.Id,
                ExpectedPrice = nightlyPrice,
                BookingCode = booking?.Code,
                Name = name,
                Phone = phone,
                Nationality = txtNationality.Text.Trim(),
                Gender = txtGender.Text,
                BirthDate = birthDate?.ToString(IsoDate, CultureInfo.InvariantCulture),
                IdentityDocument = id,
                Address = txtAddress.Text.Trim(),
                CheckIn = checkIn.ToString(IsoDate, CultureInfo.InvariantCulture)
            };
            string summary = $"Khách: {name}\nPhòng: {room.Number}\nNgày nhận: {checkIn:dd/MM/yyyy}\nGiá mỗi đêm: {UiTheme.Money(nightlyPrice)}";
            if (booking != null) summary += "\nMã đặt phòng: " + booking.Code;
            if (MessageBox.Show(this, summary, "Xác nhận nhận phòng", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;

            await WithInputsLockedAsync(btnAlloteRoom, async () =>
            {
                int stayId;
                try
                {
                    stayId = await HotelServices.RegisterCustomerAsync(customer);
                }
                catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.Conflict)
                {
                    await cloud.RefreshAsync();
                    throw;
                }
                if (IsDisposed) return;
                ClearInputs();
                await cloud.RefreshAsync();
                if (!IsDisposed)
                    MessageBox.Show(this, $"Đã nhận phòng {room.Number}. Mã lưu trú: {stayId}.", "Nhận phòng",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        }

        private async Task WithInputsLockedAsync(Control button, Func<Task> action)
        {
            guestFields.Enabled = stayFields.Enabled = false;
            try
            {
                await cloud.WriteAsync(button, action);
            }
            finally
            {
                if (!IsDisposed)
                {
                    guestFields.Enabled = stayFields.Enabled = true;
                    UpdateBookingControls();
                }
            }
        }

        private void UpdateBookingControls()
        {
            bool fromBooking = booking != null;
            bookingCode.ReadOnly = fromBooking;
            findBooking.Text = fromBooking ? "Bỏ đơn" : "Tìm đơn";
            txtRoomNoCaption.Text = fromBooking ? "Phòng theo đơn" : "Phòng trống";
            txtCheckin.Enabled = txtBed.Enabled = txtRoom.Enabled = txtRoomNo.Enabled = !fromBooking;
        }

        private void ShowInputError(Control input, string message)
        {
            MessageBox.Show(this, message, "Nhận phòng", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            input.Focus();
        }

        public void ClearInputs()
        {
            booking = null;
            bookingCode.Clear();
            txtName.Clear();
            txtContact.Clear();
            txtNationality.Clear();
            txtGender.SelectedIndex = -1;
            txtDobCaption.Checked = false;
            txtDob.Value = HotelToday;
            txtIDProof.Clear();
            txtAddress.Clear();
            txtCheckin.Value = HotelToday;
            if (txtBed.Items.Count > 0) txtBed.SelectedIndex = 0;
            if (txtRoom.Items.Count > 0) txtRoom.SelectedIndex = 0;
            FillRooms(null);
            UpdateBookingControls();
        }
    }
}
