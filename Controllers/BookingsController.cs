using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;
using HotelApp.Models;

namespace HotelApp.Controllers;

public class BookingsController : Controller
{
    private readonly DbHelper _db;
    public BookingsController(DbHelper db) => _db = db;

    public IActionResult Index(string? search, string? status)
    {
        bool isStaff = HttpContext.Session.GetInt32("staff_id") != null;
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (!isStaff && guestId == null) return RedirectToAction("Login", "Auth");

        var bookings = new List<Booking>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();

        if (isStaff)
        {
            var where = new List<string> { "1=1" };
            if (!string.IsNullOrEmpty(search))
            { where.Add("(g.name_guest ILIKE @s OR g.familia ILIKE @s)"); cmd.Parameters.AddWithValue("s", $"%{search}%"); }
            if (!string.IsNullOrEmpty(status))
            { where.Add("p.statys = @st"); cmd.Parameters.AddWithValue("st", status); }

            cmd.CommandText = $@"SELECT p.id_progivanie, g.name_guest||' '||g.familia,
                n.id_nomer, k.nazvanie, p.date_zaezd, p.date_viesd, p.price::numeric, p.statys
                FROM progivanie p
                JOIN guests g ON g.id_guests = p.id_guests
                JOIN nomer n ON n.id_nomer = p.id_nomer
                JOIN kategoria_nomer k ON k.id_kategoria_nomer = n.id_kategoria_nomer
                WHERE {string.Join(" AND ", where)} ORDER BY p.id_progivanie DESC";
        }
        else
        {
            cmd.CommandText = @"SELECT p.id_progivanie, n.id_nomer, k.nazvanie,
                p.date_zaezd, p.date_viesd, p.price::numeric, p.statys
                FROM progivanie p
                JOIN nomer n ON n.id_nomer = p.id_nomer
                JOIN kategoria_nomer k ON k.id_kategoria_nomer = n.id_kategoria_nomer
                WHERE p.id_guests = @g ORDER BY p.id_progivanie DESC";
            cmd.Parameters.AddWithValue("g", guestId!.Value);
        }

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (isStaff)
                bookings.Add(new Booking { Id = r.GetInt32(0), GuestName = r.GetString(1),
                    RoomId = r.GetInt32(2), Category = r.GetString(3),
                    DateIn = r.GetDateTime(4), DateOut = r.GetDateTime(5),
                    Price = r.GetDecimal(6), Status = r.GetString(7) });
            else
                bookings.Add(new Booking { Id = r.GetInt32(0), RoomId = r.GetInt32(1),
                    Category = r.GetString(2), DateIn = r.GetDateTime(3), DateOut = r.GetDateTime(4),
                    Price = r.GetDecimal(5), Status = r.GetString(6) });
        }

        ViewBag.IsStaff = isStaff;
        return View(bookings);
    }

    public IActionResult Create()
    {
        if (HttpContext.Session.GetInt32("staff_id") == null) return RedirectToAction("Login", "Auth");
        ViewBag.Guests = GetGuests();
        ViewBag.Rooms = GetFreeRooms();
        return View();
    }

    [HttpPost]
    public IActionResult Create(int id_guests, int id_nomer, string date_zaezd, string date_viesd, decimal price)
    {
        int? staffId = HttpContext.Session.GetInt32("staff_id");
        if (staffId == null) return RedirectToAction("Login", "Auth");

        var dIn = DateTime.Parse(date_zaezd);
        var dOut = DateTime.Parse(date_viesd);

        using var conn = _db.GetConnection();

        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = @"SELECT COUNT(*) FROM progivanie
            WHERE id_nomer = @n AND statys = 'Активно'
              AND date_zaezd < @dOut AND date_viesd > @dIn";
        checkCmd.Parameters.AddWithValue("n", id_nomer);
        checkCmd.Parameters.AddWithValue("dIn", dIn);
        checkCmd.Parameters.AddWithValue("dOut", dOut);
        var overlap = (long)checkCmd.ExecuteScalar()!;
        if (overlap > 0)
        { TempData["Error"] = "Номер занят в выбранные даты."; return RedirectToAction("Create"); }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"INSERT INTO progivanie (id_guests, id_nomer, id_sotrudnik, date_zaezd, date_viesd, price, statys)
            VALUES (@g,@n,@s,@di,@do,@p,'Активно') RETURNING id_progivanie";
        cmd.Parameters.AddWithValue("g", id_guests);
        cmd.Parameters.AddWithValue("n", id_nomer);
        cmd.Parameters.AddWithValue("s", staffId.Value);
        cmd.Parameters.AddWithValue("di", dIn);
        cmd.Parameters.AddWithValue("do", dOut);
        cmd.Parameters.AddWithValue("p", price);
        int bookingId = (int)cmd.ExecuteScalar()!;

        using var cmdP = conn.CreateCommand();
        cmdP.CommandText = @"INSERT INTO plateg (id_sotrudnik, id_progivanie, id_type_plateg, date_plateg, summa)
            SELECT @sid, @pid, id_type_plateg, @dt, @sm FROM type_plateg ORDER BY id_type_plateg LIMIT 1";
        cmdP.Parameters.AddWithValue("sid", staffId.Value);
        cmdP.Parameters.AddWithValue("pid", bookingId);
        cmdP.Parameters.AddWithValue("dt", DateTime.Now);
        cmdP.Parameters.AddWithValue("sm", price);
        cmdP.ExecuteNonQuery();

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = "UPDATE nomer SET nimer_status = 'Занят' WHERE id_nomer = @id";
        cmd2.Parameters.AddWithValue("id", id_nomer);
        cmd2.ExecuteNonQuery();

        TempData["Success"] = "Бронирование создано.";
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult UpdateStatus(int id, string statys)
    {
        if (HttpContext.Session.GetInt32("staff_id") == null) return RedirectToAction("Login", "Auth");
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_nomer FROM progivanie WHERE id_progivanie = @id";
        cmd.Parameters.AddWithValue("id", id);
        int roomId = (int)cmd.ExecuteScalar()!;

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = "UPDATE progivanie SET statys = @s WHERE id_progivanie = @id";
        cmd2.Parameters.AddWithValue("s", statys);
        cmd2.Parameters.AddWithValue("id", id);
        cmd2.ExecuteNonQuery();

        if (statys is "Завершено" or "Отменено")
        {
            using var checkCmd = conn.CreateCommand();
            checkCmd.CommandText = "SELECT COUNT(*) FROM progivanie WHERE id_nomer = @rid AND statys = 'Активно' AND id_progivanie != @bid";
            checkCmd.Parameters.AddWithValue("rid", roomId);
            checkCmd.Parameters.AddWithValue("bid", id);
            var active = (long)checkCmd.ExecuteScalar()!;
            if (active == 0)
            {
                using var cmd3 = conn.CreateCommand();
                cmd3.CommandText = "UPDATE nomer SET nimer_status = 'Свободен' WHERE id_nomer = @id";
                cmd3.Parameters.AddWithValue("id", roomId);
                cmd3.ExecuteNonQuery();
            }
        }
        TempData["Success"] = "Статус обновлён.";
        return RedirectToAction("Index");
    }

    [HttpPost]
    public IActionResult Cancel(int id)
    {
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (guestId == null) return RedirectToAction("Login", "Auth");
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_nomer FROM progivanie WHERE id_progivanie = @id AND id_guests = @g AND statys = 'Активно'";
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("g", guestId.Value);
        var roomId = cmd.ExecuteScalar();
        if (roomId == null) { TempData["Error"] = "Бронирование не найдено."; return RedirectToAction("Index"); }

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = "UPDATE progivanie SET statys = 'Отменено' WHERE id_progivanie = @id";
        cmd2.Parameters.AddWithValue("id", id);
        cmd2.ExecuteNonQuery();

        int rid = (int)roomId;
        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM progivanie WHERE id_nomer = @rid AND statys = 'Активно' AND id_progivanie != @bid";
        checkCmd.Parameters.AddWithValue("rid", rid);
        checkCmd.Parameters.AddWithValue("bid", id);
        var active = (long)checkCmd.ExecuteScalar()!;
        if (active == 0)
        {
            using var cmd3 = conn.CreateCommand();
            cmd3.CommandText = "UPDATE nomer SET nimer_status = 'Свободен' WHERE id_nomer = @rid";
            cmd3.Parameters.AddWithValue("rid", rid);
            cmd3.ExecuteNonQuery();
        }

        TempData["Success"] = "Бронирование отменено.";
        return RedirectToAction("Index");
    }

    private List<(int, string, string)> GetGuests()
    {
        var list = new List<(int, string, string)>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_guests, name_guest, familia FROM guests ORDER BY familia";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1), r.GetString(2)));
        return list;
    }

    private List<(int, string, decimal)> GetFreeRooms()
    {
        var list = new List<(int, string, decimal)>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT n.id_nomer, k.nazvanie, n.price_sytki::numeric
            FROM nomer n JOIN kategoria_nomer k ON k.id_kategoria_nomer = n.id_kategoria_nomer
            WHERE n.nimer_status = 'Свободен' ORDER BY n.id_nomer";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1), r.GetDecimal(2)));
        return list;
    }
}
