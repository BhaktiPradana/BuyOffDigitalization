namespace BuyOff.Models
{
    public class User
    {
        public int UserId { get; set; }
        public string EmployeeBadgeNumber { get; set; }
        public string FullName { get; set; }
        public string Role { get; set; }
        public string Email { get; set; }
        public string PasswordHash { get; set; }
    }
}
