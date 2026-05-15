using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;
using HotelApp.Models;

namespace HotelApp.Controllers;

public class ProfileController : Controller
{
    private readonly DbHelper _db;
    public ProfileController(DbHelper db) => _db = db;

    public IActionResult Index()
    {
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (guestId == null) return RedirectToAction("Login", "Auth");

        Guest? guest = null;
        var bookings = new List<Booking>();
        var orders = new List<ServiceOrder>();

        using var conn = _db.GetConnection();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT name_guest, familia, otchestvo, phone, email, passport_series, passport_number, avatar FROM guests WHERE id_guests = @id";
        cmd.Parameters.AddWithValue("id", guestId.Value);
        using var r = cmd.ExecuteReader();
        if (r.Read())
            guest = new Guest { Id = guestId.Value, Name = r.GetString(0), Familia = r.GetString(1),
                Otchestvo = r.IsDBNull(2) ? null : r.GetString(2), Phone = r.GetString(3),
                Email = r.GetString(4), PassportSeries = r.IsDBNull(5) ? null : r.GetString(5),
                PassportNumber = r.IsDBNull(6) ? null : r.GetString(6),
                Avatar = r.IsDBNull(7) ? null : r.GetString(7) };
        r.Close();

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = @"SELECT p.id_progivanie, k.nazvanie, n.id_nomer,
            p.date_zaezd, p.date_viesd, p.price::numeric, p.statys
            FROM progivanie p JOIN nomer n ON n.id_nomer = p.id_nomer
            JOIN kategoria_nomer k ON k.id_kategoria_nomer = n.id_kategoria_nomer
            WHERE p.id_guests = @id ORDER BY p.id_progivanie DESC";
        cmd2.Parameters.AddWithValue("id", guestId.Value);
        using var r2 = cmd2.ExecuteReader();
        while (r2.Read())
            bookings.Add(new Booking { Id = r2.GetInt32(0), Category = r2.GetString(1),
                RoomId = r2.GetInt32(2), DateIn = r2.GetDateTime(3), DateOut = r2.GetDateTime(4),
                Price = r2.GetDecimal(5), Status = r2.GetString(6) });
        r2.Close();

        using var cmd3 = conn.CreateCommand();
        cmd3.CommandText = @"SELECT z.id_zakaz, y.name_ysluga, y.price::numeric,
            z.count_ysluga, z.summa::numeric, z.date_zakaz, z.statys_zakaz
            FROM zakaz_yslug z JOIN ysluga y ON y.id_ysluga = z.id_ysluga
            JOIN progivanie p ON p.id_progivanie = z.id_progivanie
            WHERE p.id_guests = @id ORDER BY z.id_zakaz DESC";
        cmd3.Parameters.AddWithValue("id", guestId.Value);
        using var r3 = cmd3.ExecuteReader();
        while (r3.Read())
            orders.Add(new ServiceOrder { Id = r3.GetInt32(0), ServiceName = r3.GetString(1),
                Summa = r3.GetDecimal(4), Count = r3.GetInt32(3),
                Date = r3.GetDateTime(5), Status = r3.IsDBNull(6) ? "" : r3.GetString(6) });

        ViewBag.Bookings = bookings;
        ViewBag.Orders = orders;
        return View(guest);
    }

    [HttpPost]
    public IActionResult Update(string name_guest, string familia, string? otchestvo, string phone, string email)
    {
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (guestId == null) return RedirectToAction("Login", "Auth");

        var nameRegex = new System.Text.RegularExpressions.Regex(@"^[А-ЯЁA-Z][А-Яа-яЁёA-Za-z\-]{0,49}$");
        if (string.IsNullOrWhiteSpace(name_guest) || !nameRegex.IsMatch(name_guest))
        { TempData["Error"] = "Имя: только буквы, первая буква заглавная."; return RedirectToAction("Index"); }
        if (string.IsNullOrWhiteSpace(familia) || !nameRegex.IsMatch(familia))
        { TempData["Error"] = "Фамилия: только буквы, первая буква заглавная."; return RedirectToAction("Index"); }
        if (!string.IsNullOrWhiteSpace(otchestvo) && !nameRegex.IsMatch(otchestvo))
        { TempData["Error"] = "Отчество: только буквы, первая буква заглавная."; return RedirectToAction("Index"); }
        if (!System.Text.RegularExpressions.Regex.IsMatch(phone ?? "", @"^\+\d{11}$"))
        { TempData["Error"] = "Телефон: формат +79001234567 (+ и 11 цифр)."; return RedirectToAction("Index"); }
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        { TempData["Error"] = "Введите корректный email."; return RedirectToAction("Index"); }

        try
        {
            using var conn = _db.GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE guests SET name_guest=@n, familia=@f, otchestvo=@o, phone=@ph, email=@em WHERE id_guests=@id";
            cmd.Parameters.AddWithValue("n", name_guest);
            cmd.Parameters.AddWithValue("f", familia);
            cmd.Parameters.AddWithValue("o", (object?)otchestvo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("ph", phone!);
            cmd.Parameters.AddWithValue("em", email);
            cmd.Parameters.AddWithValue("id", guestId.Value);
            cmd.ExecuteNonQuery();
            TempData["Success"] = "Данные обновлены.";
        }
        catch (Exception ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> UploadAvatar(IFormFile avatar)
    {
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (guestId == null) return RedirectToAction("Login", "Auth");
        if (avatar == null || avatar.Length == 0) { TempData["Error"] = "Файл не выбран."; return RedirectToAction("Index"); }

        var ext = Path.GetExtension(avatar.FileName).ToLower();
        var allowed = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp" };
        if (!allowed.Contains(ext)) { TempData["Error"] = "Недопустимый формат."; return RedirectToAction("Index"); }

        var filename = $"{guestId}_{Guid.NewGuid():N}{ext}";
        var dir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "avatars");
        Directory.CreateDirectory(dir);
        using var stream = System.IO.File.Create(Path.Combine(dir, filename));
        await avatar.CopyToAsync(stream);

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE guests SET avatar=@a WHERE id_guests=@id";
        cmd.Parameters.AddWithValue("a", filename);
        cmd.Parameters.AddWithValue("id", guestId.Value);
        cmd.ExecuteNonQuery();

        TempData["Success"] = "Аватар обновлён.";
        return RedirectToAction("Index");
    }
}
