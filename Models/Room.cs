namespace HotelData
{
    public sealed class Room
    {
        public const string Ready = "Sẵn sàng";
        public const string Occupied = "Có khách";
        public const string NeedsCleaningText = "Cần dọn";

        public int Id { get; set; }
        public string Number { get; set; }
        public string Type { get; set; }
        public string Bed { get; set; }
        public long Price { get; set; }
        [System.ComponentModel.Browsable(false)]
        public bool IsOccupied { get; set; }

        [System.ComponentModel.Browsable(false)]
        public bool NeedsCleaning { get; set; }

        public string RoomStatus => IsOccupied ? Occupied : NeedsCleaning ? NeedsCleaningText : Ready;
    }
}
