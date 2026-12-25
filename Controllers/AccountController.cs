using BuyOff.Models;
using Dapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using System.Security.Claims;

namespace BuyOff.Controllers
{
    public class AccountController : Controller
    {
        private readonly string _connString;

        public AccountController(IConfiguration config)
        {
            _connString = config.GetConnectionString("DefaultConnection");
        }

        public IActionResult Login() => View();
        public IActionResult Register() => View();

        [HttpPost]
        public async Task<IActionResult> Register(User user, string Password)
        {
            using var db = new SqlConnection(_connString);

            string passwordHash = BCrypt.Net.BCrypt.HashPassword(Password);

            var sql = @"INSERT INTO Users (EmployeeBadgeNumber, FullName, Role, Email, PasswordHash)
                        VALUES (@EmployeeBadgeNumber, @FullName, @Role, @Email, @PasswordHash)";

            await db.ExecuteAsync(sql, new
            {
                user.EmployeeBadgeNumber,
                user.FullName,
                user.Role,
                user.Email,
                PasswordHash = passwordHash
            });

            return RedirectToAction("Login");
        }

        [HttpPost]
        public async Task<IActionResult> Login(string badgeNumber, string password)
        {
            using var db = new SqlConnection(_connString);
            var user = await db.QueryFirstOrDefaultAsync<dynamic>(
                "SELECT * FROM Users WHERE EmployeeBadgeNumber = @badgeNumber", new { badgeNumber });

            if (user != null && BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            {

                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.Name, user.EmployeeBadgeNumber),
                    new Claim("FullName", user.FullName),
                    new Claim(ClaimTypes.Role, user.Role)
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity));

                return RedirectToAction("Index", "Home");
            }

            ViewBag.Error = "Invalid Badge Number or Password";
            return View();
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }
    }
}
