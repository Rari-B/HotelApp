using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;

namespace HotelApp.Controllers;

public class PaymentsController : Controller
{
    private readonly DbHelper _db;
    public PaymentsController(DbHelper db) => _db = db;

    // GET /Payments
    public IActionResult Index()
    {
        bool isStaff = HttpContext.Session.GetInt32("staff_id") != null;
        bool isGuest = HttpContext.Session.GetInt32("guest_id") != null;
        if (!isStaff && !isGuest) return RedirectToAction("Login", "Auth");

        var payments = new List<dynamic>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();

        if (isStaff)
        {
            cmd.CommandText = @"
                SELECT pl.id_plateg,
                       g.name_guest || ' ' || g.familia AS guest_name,
                       p.id_progivanie,
                       tp.nazvanie AS payment_type,
                       pl.summa,
                       pl.date_plateg,
                       pl.id_zakaz
                FROM plateg pl
                JOIN progivanie p ON p.id_progivanie = pl.id_progivanie
                JOIN guests g ON g.id_guests = p.id_guests
                JOIN type_plateg tp ON tp.id_type_plateg = pl.id_type_plateg
                ORDER BY pl.id_plateg DESC";
        }
        else
        {
            cmd.CommandText = @"
                SELECT pl.id_plateg,
                       p.id_progivanie,
                       tp.nazvanie AS payment_type,
                       pl.summa,
                       pl.date_plateg
                FROM plateg pl
                JOIN progivanie p ON p.id_progivanie = pl.id_progivanie
                JOIN guests g ON g.id_guests = p.id_guests
                JOIN type_plateg tp ON tp.id_type_plateg = pl.id_type_plateg
                WHERE g.id_guests = @gid
                ORDER BY pl.id_plateg DESC";
            cmd.Parameters.AddWithValue("gid", HttpContext.Session.GetInt32("guest_id")!.Value);
        }

        var rows = new List<(int Id, string GuestName, int BookingId, string Type, decimal Summa, DateTime Date, int? OrderId)>();
        using var r = cmd.ExecuteReader();
        if (isStaff)
        {
            while (r.Read())
                rows.Add((r.GetInt32(0), r.GetString(1), r.GetInt32(2), r.GetString(3),
                    r.GetDecimal(4), r.GetDateTime(5), r.IsDBNull(6) ? null : r.GetInt32(6)));
        }
        else
        {
            while (r.Read())
                rows.Add((r.GetInt32(0), "", r.GetInt32(1), r.GetString(2),
                    r.GetDecimal(3), r.GetDateTime(4), null));
        }

        ViewBag.Payments = rows;
        ViewBag.IsStaff = isStaff;
        ViewData["Title"] = "Платежи";
        ViewData["Active"] = "payments";
        return View();
    }

    // GET /Payments/Create
    public IActionResult Create()
    {
        if (HttpContext.Session.GetInt32("staff_id") == null) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();

        cmd.CommandText = "SELECT id_type_plateg, nazvanie FROM type_plateg ORDER BY nazvanie";
        var types = new List<(int, string)>();
        using var r1 = cmd.ExecuteReader();
        while (r1.Read()) types.Add((r1.GetInt32(0), r1.GetString(1)));
        r1.Close();

        cmd.CommandText = @"
            SELECT p.id_progivanie,
                   g.name_guest || ' ' || g.familia AS guest_name,
                   n.id_nomer,
                   p.price::numeric
            FROM progivanie p
            JOIN guests g ON g.id_guests = p.id_guests
            JOIN nomer n ON n.id_nomer = p.id_nomer
            ORDER BY p.id_progivanie DESC";
        var bookings = new List<(int, string, int, decimal)>();
        using var r2 = cmd.ExecuteReader();
        while (r2.Read()) bookings.Add((r2.GetInt32(0), r2.GetString(1), r2.GetInt32(2), r2.GetDecimal(3)));
        r2.Close();

        cmd.CommandText = @"
            SELECT id_zakaz, id_progivanie, name_ysluga, summa::numeric
            FROM zakaz_yslug z JOIN ysluga y ON y.id_ysluga = z.id_ysluga
            ORDER BY z.id_zakaz";
        var orders = new List<(int, int, string, decimal)>();
        using var r3 = cmd.ExecuteReader();
        while (r3.Read()) orders.Add((r3.GetInt32(0), r3.GetInt32(1), r3.GetString(2), r3.GetDecimal(3)));

        ViewBag.PaymentTypes = types;
        ViewBag.Bookings = bookings;
        ViewBag.ServiceOrders = orders;
        ViewData["Title"] = "Новый платёж";
        return View();
    }

    // POST /Payments/Create
    [HttpPost]
    public IActionResult Create(int id_progivanie, int id_type_plateg)
    {
        int? staffId = HttpContext.Session.GetInt32("staff_id");
        if (staffId == null) return RedirectToAction("Login", "Auth");

        try
        {
            using var conn = _db.GetConnection();

            // Get booking price
            using var priceCmd = conn.CreateCommand();
            priceCmd.CommandText = "SELECT p.price::numeric FROM progivanie p WHERE p.id_progivanie = @pid";
            priceCmd.Parameters.AddWithValue("pid", id_progivanie);
            var priceResult = priceCmd.ExecuteScalar();
            if (priceResult == null || priceResult == DBNull.Value)
            { TempData["Error"] = "Бронирование не найдено."; return RedirectToAction("Create"); }
            decimal bookingPrice = (decimal)priceResult;

            // Create payment for booking
            using var cmd1 = conn.CreateCommand();
            cmd1.CommandText = @"
                INSERT INTO plateg (id_sotrudnik, id_progivanie, id_type_plateg, date_plateg, summa)
                VALUES (@sid, @pid, @tid, @dt, @sm)";
            cmd1.Parameters.AddWithValue("sid", staffId.Value);
            cmd1.Parameters.AddWithValue("pid", id_progivanie);
            cmd1.Parameters.AddWithValue("tid", id_type_plateg);
            cmd1.Parameters.AddWithValue("dt", DateTime.Now);
            cmd1.Parameters.AddWithValue("sm", bookingPrice);
            cmd1.ExecuteNonQuery();

            // Get service orders for this booking
            using var ordersCmd = conn.CreateCommand();
            ordersCmd.CommandText = "SELECT id_zakaz, summa::numeric FROM zakaz_yslug WHERE id_progivanie = @pid";
            ordersCmd.Parameters.AddWithValue("pid", id_progivanie);
            using var r = ordersCmd.ExecuteReader();
            var orderList = new List<(int id, decimal summa)>();
            while (r.Read()) orderList.Add((r.GetInt32(0), r.GetDecimal(1)));
            r.Close();

            // Create payment for each service order
            foreach (var o in orderList)
            {
                using var cmd2 = conn.CreateCommand();
                cmd2.CommandText = @"
                    INSERT INTO plateg (id_sotrudnik, id_progivanie, id_type_plateg, id_zakaz, date_plateg, summa)
                    VALUES (@sid, @pid, @tid, @zid, @dt, @sm)";
                cmd2.Parameters.AddWithValue("sid", staffId.Value);
                cmd2.Parameters.AddWithValue("pid", id_progivanie);
                cmd2.Parameters.AddWithValue("tid", id_type_plateg);
                cmd2.Parameters.AddWithValue("zid", o.id);
                cmd2.Parameters.AddWithValue("dt", DateTime.Now);
                cmd2.Parameters.AddWithValue("sm", o.summa);
                cmd2.ExecuteNonQuery();
            }

            TempData["Success"] = $"Платёж на {bookingPrice:N2} ₽ (проживание) + {orderList.Count} заказов услуг зарегистрирован.";
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Ошибка: {ex.Message}";
        }
        return RedirectToAction("Index");
    }

    public IActionResult Edit(int id)
    {
        if (HttpContext.Session.GetInt32("staff_id") == null) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT p.id_plateg, p.id_progivanie, p.id_type_plateg, p.summa::numeric,
            p.date_plateg, p.id_zakaz FROM plateg p WHERE p.id_plateg = @id";
        cmd.Parameters.AddWithValue("id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) { TempData["Error"] = "Платёж не найден."; return RedirectToAction("Index"); }

        ViewBag.PaymentId = r.GetInt32(0);
        ViewBag.BookingId = r.GetInt32(1);
        ViewBag.TypeId = r.GetInt32(2);
        ViewBag.Summa = r.GetDecimal(3);
        ViewBag.Date = r.GetDateTime(4);
        ViewBag.OrderId = r.IsDBNull(5) ? (int?)null : r.GetInt32(5);
        r.Close();

        cmd.CommandText = "SELECT id_type_plateg, nazvanie FROM type_plateg ORDER BY nazvanie";
        var types = new List<(int, string)>();
        using var r2 = cmd.ExecuteReader();
        while (r2.Read()) types.Add((r2.GetInt32(0), r2.GetString(1)));
        ViewBag.PaymentTypes = types;

        ViewData["Title"] = "Редактировать платёж";
        return View();
    }

    [HttpPost]
    public IActionResult Edit(int id, int id_type_plateg, string summa, int? id_zakaz)
    {
        if (HttpContext.Session.GetInt32("staff_id") == null) return RedirectToAction("Login", "Auth");

        if (!decimal.TryParse(summa.Replace(',', '.'),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out decimal summaVal) || summaVal < 0)
        {
            TempData["Error"] = "Некорректная сумма платежа.";
            return RedirectToAction("Edit", new { id });
        }

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"UPDATE plateg SET id_type_plateg = @tid, id_zakaz = @zid, summa = @sm
            WHERE id_plateg = @id";
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("tid", id_type_plateg);
        cmd.Parameters.AddWithValue("zid", id_zakaz.HasValue ? (object)id_zakaz.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("sm", summaVal);
        cmd.ExecuteNonQuery();

        TempData["Success"] = "Платёж обновлён.";
        return RedirectToAction("Index");
    }
}
