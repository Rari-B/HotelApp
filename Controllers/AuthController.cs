using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;
using System.Collections.Concurrent;
using BC = BCrypt.Net.BCrypt;

namespace HotelApp.Controllers;

public class AuthController : Controller
{
    private readonly DbHelper _db;
    public AuthController(DbHelper db) => _db = db;

    // In-memory lockout store: key = "guest:email" or "staff:number"
    // Value = (attempts, lockUntil)
    private static readonly ConcurrentDictionary<string, (int Attempts, DateTime? LockUntil)>
        _lockout = new(StringComparer.OrdinalIgnoreCase);

    private const int MaxAttempts = 5;
    private const int LockMinutes = 5;

    // GET /Auth/Login
    public IActionResult Login(string type = "guest") => View((object)type);

    // POST /Auth/LoginGuest
    [HttpPost]
    public IActionResult LoginGuest(string email, string password)
    {
        var key = $"guest:{email}";
        var (attempts, lockUntil) = _lockout.GetOrAdd(key, _ => (0, null));

        // Проверка активной блокировки
        if (lockUntil.HasValue && lockUntil.Value > DateTime.Now)
        {
            var remaining = (int)(lockUntil.Value - DateTime.Now).TotalSeconds;
            ViewBag.Error = $"Аккаунт заблокирован. Попробуйте через {remaining} сек.";
            return View("Login", (object)"guest");
        }

        // Если блокировка истекла — сбросить счётчик
        if (lockUntil.HasValue && lockUntil.Value <= DateTime.Now)
        {
            _lockout[key] = (0, null);
            attempts = 0;
        }

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_guests, password_hash FROM guests WHERE email = @e";
        cmd.Parameters.AddWithValue("e", email);
        using var r = cmd.ExecuteReader();
        if (r.Read() && BC.Verify(password, r.GetString(1)))
        {
            HttpContext.Session.SetInt32("guest_id", r.GetInt32(0));
            _lockout.TryRemove(key, out _);
            return RedirectToAction("Index", "Home");
        }

        attempts++;
        if (attempts >= MaxAttempts)
        {
            _lockout[key] = (attempts, DateTime.Now.AddMinutes(LockMinutes));
            ViewBag.Error = $"Слишком много попыток. Вход заблокирован на {LockMinutes} минут.";
        }
        else
        {
            _lockout[key] = (attempts, null);
            ViewBag.Error = $"Неверный email или пароль. Попытка {attempts} из {MaxAttempts}.";
        }
        return View("Login", (object)"guest");
    }

    // POST /Auth/LoginStaff
    [HttpPost]
    public IActionResult LoginStaff(string number, string parol)
    {
        var key = $"staff:{number}";
        var (attempts, lockUntil) = _lockout.GetOrAdd(key, _ => (0, null));

        // Проверка активной блокировки
        if (lockUntil.HasValue && lockUntil.Value > DateTime.Now)
        {
            var remaining = (int)(lockUntil.Value - DateTime.Now).TotalSeconds;
            ViewBag.Error = $"Аккаунт заблокирован. Попробуйте через {remaining} сек.";
            return View("Login", (object)"staff");
        }

        // Если блокировка истекла — сбросить счётчик
        if (lockUntil.HasValue && lockUntil.Value <= DateTime.Now)
        {
            _lockout[key] = (0, null);
            attempts = 0;
        }

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_sotrudnik, parol, id_prava_dostupa FROM sotrudnik WHERE number = @n";
        cmd.Parameters.AddWithValue("n", number);
        using var r = cmd.ExecuteReader();
        if (r.Read() && BC.Verify(parol, r.GetString(1)))
        {
            HttpContext.Session.SetInt32("staff_id", r.GetInt32(0));
            HttpContext.Session.SetInt32("staff_prava", r.GetInt32(2));
            _lockout.TryRemove(key, out _);
            return RedirectToAction("Index", "Home");
        }

        attempts++;
        if (attempts >= MaxAttempts)
        {
            _lockout[key] = (attempts, DateTime.Now.AddMinutes(LockMinutes));
            ViewBag.Error = $"Слишком много попыток. Вход заблокирован на {LockMinutes} минут.";
        }
        else
        {
            _lockout[key] = (attempts, null);
            ViewBag.Error = $"Неверный номер или пароль. Попытка {attempts} из {MaxAttempts}.";
        }
        return View("Login", (object)"staff");
    }

    // GET /Auth/Register
    public IActionResult Register(string type = "guest")
    {
        if (type == "staff" && HttpContext.Session.GetInt32("staff_id") == null)
            type = "guest";
        ViewBag.Type = type;
        ViewBag.Positions = GetPositions();
        ViewBag.AccessRights = GetAccessRights();
        return View();
    }

    // POST /Auth/RegisterGuest
    [HttpPost]
    public IActionResult RegisterGuest(string name_guest, string familia, string? otchestvo,
        string phone, string email, string passport_series, string passport_number, string password)
    {
        // Валидация имени/фамилии/отчества
        var nameRegex = new System.Text.RegularExpressions.Regex(@"^[А-ЯЁA-Z][А-Яа-яЁёA-Za-z\-]{0,49}$");
        if (string.IsNullOrWhiteSpace(name_guest) || !nameRegex.IsMatch(name_guest))
        { TempData["Error"] = "Имя: только буквы, первая буква заглавная."; return RedirectToAction("Register", new { type = "guest" }); }
        if (string.IsNullOrWhiteSpace(familia) || !nameRegex.IsMatch(familia))
        { TempData["Error"] = "Фамилия: только буквы, первая буква заглавная."; return RedirectToAction("Register", new { type = "guest" }); }
        if (!string.IsNullOrWhiteSpace(otchestvo) && !nameRegex.IsMatch(otchestvo))
        { TempData["Error"] = "Отчество: только буквы, первая буква заглавная."; return RedirectToAction("Register", new { type = "guest" }); }

        // Валидация телефона
        if (!System.Text.RegularExpressions.Regex.IsMatch(phone ?? "", @"^\+\d{11}$"))
        { TempData["Error"] = "Телефон: формат +79001234567 (+ и 11 цифр)."; return RedirectToAction("Register", new { type = "guest" }); }

        // Валидация email
        if (string.IsNullOrWhiteSpace(email) || email.Length > 100 || !email.Contains('@'))
        { TempData["Error"] = "Введите корректный email (не более 100 символов)."; return RedirectToAction("Register", new { type = "guest" }); }

        // Валидация паспорта
        if (!System.Text.RegularExpressions.Regex.IsMatch(passport_series ?? "", @"^\d{4}$"))
        { TempData["Error"] = "Серия паспорта: ровно 4 цифры."; return RedirectToAction("Register", new { type = "guest" }); }
        if (!System.Text.RegularExpressions.Regex.IsMatch(passport_number ?? "", @"^\d{6}$"))
        { TempData["Error"] = "Номер паспорта: ровно 6 цифр."; return RedirectToAction("Register", new { type = "guest" }); }

        // Валидация пароля
        if (string.IsNullOrEmpty(password) || password.Length < 8)
        { TempData["Error"] = "Пароль должен содержать минимум 8 символов."; return RedirectToAction("Register", new { type = "guest" }); }

        var hash = BC.HashPassword(password);
        try
        {
            using var conn = _db.GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO guests (name_guest, familia, otchestvo, phone, email,
                passport_series, passport_number, password_hash)
                VALUES (@n,@f,@o,@ph,@em,@ps,@pn,@h)";
            cmd.Parameters.AddWithValue("n", name_guest);
            cmd.Parameters.AddWithValue("f", familia);
            cmd.Parameters.AddWithValue("o", (object?)otchestvo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("ph", phone!);
            cmd.Parameters.AddWithValue("em", email!);
            cmd.Parameters.AddWithValue("ps", passport_series!);
            cmd.Parameters.AddWithValue("pn", passport_number!);
            cmd.Parameters.AddWithValue("h", hash);
            cmd.ExecuteNonQuery();
            TempData["Success"] = "Регистрация прошла успешно. Войдите.";
            return RedirectToAction("Login");
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Ошибка: {ex.Message}";
            return RedirectToAction("Register", new { type = "guest" });
        }
    }

    private bool IsAdmin()
    {
        var prava = HttpContext.Session.GetInt32("staff_prava");
        if (prava == null) return false;
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT nazvanie FROM prava_dostupa WHERE id_prava_dostupa = @id";
        cmd.Parameters.AddWithValue("id", prava.Value);
        var name = cmd.ExecuteScalar() as string;
        return name != null && (name.Contains("Администратор") || name.Contains("Admin"));
    }

    // POST /Auth/RegisterStaff
    [HttpPost]
    public IActionResult RegisterStaff(string name_sotrudnik, string familia, string? otchestvo,
        string number_phone, int id_dolgnost, int id_prava_dostupa, string password)
    {
        if (!IsAdmin())
            return RedirectToAction("Login", "Auth");

        // Валидация имени/фамилии/отчества
        var nameRegex = new System.Text.RegularExpressions.Regex(@"^[А-ЯЁA-Z][А-Яа-яЁёA-Za-z\-]{0,49}$");
        if (string.IsNullOrWhiteSpace(name_sotrudnik) || !nameRegex.IsMatch(name_sotrudnik))
        { TempData["Error"] = "Имя: только буквы, первая буква заглавная."; return RedirectToAction("Register", new { type = "staff" }); }
        if (string.IsNullOrWhiteSpace(familia) || !nameRegex.IsMatch(familia))
        { TempData["Error"] = "Фамилия: только буквы, первая буква заглавная."; return RedirectToAction("Register", new { type = "staff" }); }
        if (!string.IsNullOrWhiteSpace(otchestvo) && !nameRegex.IsMatch(otchestvo))
        { TempData["Error"] = "Отчество: только буквы, первая буква заглавная."; return RedirectToAction("Register", new { type = "staff" }); }

        // Валидация телефона
        if (!System.Text.RegularExpressions.Regex.IsMatch(number_phone ?? "", @"^\+\d{11}$"))
        { TempData["Error"] = "Телефон: формат +79001234567 (+ и 11 цифр)."; return RedirectToAction("Register", new { type = "staff" }); }

        // Валидация пароля
        if (string.IsNullOrEmpty(password) || password.Length < 8)
        { TempData["Error"] = "Пароль должен содержать минимум 8 символов."; return RedirectToAction("Register", new { type = "staff" }); }

        var hash = BC.HashPassword(password);
        try
        {
            using var conn = _db.GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"INSERT INTO sotrudnik (id_dolgnost, id_prava_dostupa,
                name_sotrudnik, familia, otchestvo, number, parol)
                VALUES (@d,@p,@n,@f,@o,@ph,@h)";
            cmd.Parameters.AddWithValue("d", id_dolgnost);
            cmd.Parameters.AddWithValue("p", id_prava_dostupa);
            cmd.Parameters.AddWithValue("n", name_sotrudnik);
            cmd.Parameters.AddWithValue("f", familia);
            cmd.Parameters.AddWithValue("o", (object?)otchestvo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("ph", number_phone!);
            cmd.Parameters.AddWithValue("h", hash);
            cmd.ExecuteNonQuery();
            TempData["Success"] = "Сотрудник зарегистрирован.";
            return RedirectToAction("Login", new { type = "staff" });
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Ошибка: {ex.Message}";
            return RedirectToAction("Register", new { type = "staff" });
        }
    }

    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        return RedirectToAction("Login");
    }

    private List<(int, string)> GetPositions()
    {
        var list = new List<(int, string)>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_dolgnost, name_dolgnost FROM dolgnost ORDER BY name_dolgnost";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1)));
        return list;
    }

    private List<(int, string)> GetAccessRights()
    {
        var list = new List<(int, string)>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_prava_dostupa, nazvanie FROM prava_dostupa ORDER BY nazvanie";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1)));
        return list;
    }
}
