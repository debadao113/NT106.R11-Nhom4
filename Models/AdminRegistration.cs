namespace HotelData
{
    public sealed class AdminRegistration
    {
        public string UsernameOrEmail { get; set; }
        public string DisplayName { get; set; }
        public string Password { get; set; }
        public string RequestId { get; set; }
        public string Quyen { get; set; } = "admin";
    }
}
