using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace HotelData
{
    internal static class HotelServices
    {
        public static Task<List<CustomerRecord>> GetCustomersAsync(string status, string name = "")
        {
            return HotelSession.SendAsync<List<CustomerRecord>>(HttpMethod.Post, "rest/v1/rpc/hotel_get_customers", new { p_status = status, p_name = name });
        }

        public static async Task<CheckInBooking> GetCheckInBookingAsync(string code)
        {
            try
            {
                return await HotelSession.SendAsync<CheckInBooking>(HttpMethod.Post, "rest/v1/rpc/hotel_get_check_in_booking",
                    new { p_code = code }).ConfigureAwait(false);
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Supabase chưa có chức năng tra mã đặt phòng. Liên hệ người quản lý project để áp dụng migration 007.", ex);
            }
        }

        public static async Task<int> RegisterCustomerAsync(CheckInRequest customer)
        {
            int id = await HotelSession.SendAsync<int>(HttpMethod.Post, "rest/v1/rpc/hotel_check_in", new { p_customer = customer }).ConfigureAwait(false);
            HotelSession.NotifyChanged("ROOMS_CHANGED");
            HotelSession.NotifyChanged("CUSTOMERS_CHANGED");
            return id;
        }

        public static async Task<bool> CheckoutAsync(int customerId, string date)
        {
            bool result = await HotelSession.SendAsync<bool>(HttpMethod.Post, "rest/v1/rpc/hotel_check_out", new { p_stay_id = customerId, p_date = date }).ConfigureAwait(false);
            HotelSession.NotifyChanged("ROOMS_CHANGED");
            HotelSession.NotifyChanged("CUSTOMERS_CHANGED");
            return result;
        }

        public static async Task<bool> UpdateCustomerAsync(int stayId, CustomerRegistration customer)
        {
            try
            {
                bool result = await HotelSession.SendAsync<bool>(
                    HttpMethod.Post,
                    "rest/v1/rpc/hotel_update_customer",
                    new
                    {
                        p_stay_id = stayId,
                        p_customer = new
                        {
                            customer.Name,
                            customer.Phone,
                            customer.Nationality,
                            customer.Gender,
                            customer.BirthDate,
                            customer.IdentityDocument,
                            customer.Address
                        }
                    }).ConfigureAwait(false);
                HotelSession.NotifyChanged("CUSTOMERS_CHANGED");
                return result;
            }
            catch (SupabaseException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
            {
                throw new InvalidOperationException("Supabase chưa có chức năng cập nhật khách hàng. Cần chạy migration 020_quan_ly_khach_hang_nhan_vien.sql.", ex);
            }
        }

        public static Task<List<EmployeeRecord>> GetEmployeesAsync()
        {
            return HotelSession.SendAsync<List<EmployeeRecord>>(HttpMethod.Get, "rest/v1/employees?select=Id:id,Name:name,Phone:phone,Gender:gender,Email:email&order=id");
        }

        public static async Task<int> AddEmployeeAsync(EmployeeRegistration employee)
        {
            var result = await HotelSession.SendAsync<List<EmployeeRecord>>(HttpMethod.Post, "rest/v1/employees?select=Id:id", new { name = employee.Name, phone = employee.Phone, gender = employee.Gender, email = employee.Email }).ConfigureAwait(false);
            HotelSession.NotifyChanged("EMPLOYEES_CHANGED");
            return result[0].Id;
        }

        public static async Task<bool> UpdateEmployeeAsync(int employeeId, EmployeeRegistration employee)
        {
            var updated = await HotelSession.SendAsync<List<EmployeeRecord>>(
                new HttpMethod("PATCH"),
                "rest/v1/employees?id=eq." + employeeId + "&select=Id:id",
                new { name = employee.Name, phone = employee.Phone, gender = employee.Gender, email = employee.Email }
            ).ConfigureAwait(false);
            if (updated == null || updated.Count == 0)
                throw new InvalidOperationException("Không tìm thấy nhân viên hoặc chưa cấp quyền cập nhật (migration 020).");
            HotelSession.NotifyChanged("EMPLOYEES_CHANGED");
            return true;
        }

        public static async Task<bool> DeleteEmployeeAsync(int employeeId)
        {
            var deleted = await HotelSession.SendAsync<List<EmployeeRecord>>(HttpMethod.Delete, "rest/v1/employees?id=eq." + employeeId + "&select=Id:id").ConfigureAwait(false);
            if (deleted.Count == 0)
                throw new InvalidOperationException("Không tìm thấy nhân viên hoặc bạn chưa có quyền xóa.");
            HotelSession.NotifyChanged("EMPLOYEES_CHANGED");
            return true;
        }
    }
}
