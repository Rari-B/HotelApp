using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;
using HotelApp.Models;

namespace HotelApp.Controllers;

public class ServicesController : Controller
{
    private readonly DbHelper _db;
    public ServicesController(DbHelper db) => _db = db;

    public IActionResult Index(string? search, decimal? priceMin, decimal? priceMax)
    {
        bool isStaff = HttpContext.Session.GetInt32("staff_id") != null;
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (!isStaff && guestId == null) return RedirectToAction("Login", "Auth");

        var services = GetServices(search, priceMin, priceMax);
        ViewBag.IsStaff = isStaff;
        ViewBag.IsGuest = guestId != null;
        ViewBag.Search = search ?? "";
        ViewBag.PriceMin = priceMin?.ToString() ?? "";
        ViewBag.PriceMax = priceMax?.ToString() ?? "";

        if (guestId != null)
        {
            var bookings = new List<(int, int, string)>();
            using var conn = _db.GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT p.id_progivanie, n.id_nomer, k.nazvanie
                FROM progivanie p JOIN nomer n ON n.id_nomer = p.id_nomer
                JOIN kategoria_nomer k ON k.id_kategoria_nomer = n.id_kategoria_nomer
                WHERE p.id_guests = @g AND p.statys = 'Активно'";
            cmd.Parameters.AddWithValue("g", guestId.Value);
            using var r = cmd.ExecuteReader();
            while (r.Read()) bookings.Add((r.GetInt32(0), r.GetInt32(1), r.GetString(2)));
            ViewBag.ActiveBookings = bookings;
        }

        return View(services);
    }

    [HttpPost]
    public IActionResult OrderGuest(int id_ysluga, int id_progivanie, int count_ysluga)
    {
        if (HttpContext.Session.GetInt32("guest_id") == null) return RedirectToAction("Login", "Auth");
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT price::numeric FROM ysluga WHERE id_ysluga = @id";
        cmd.Parameters.AddWithValue("id", id_ysluga);
        var price = (decimal)cmd.ExecuteScalar()!;
        decimal summa = price * count_ysluga;

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = @"INSERT INTO zakaz_yslug (id_ysluga, id_progivanie, count_ysluga, summa, date_zakaz, statys_zakaz)
            VALUES (@y,@p,@c,@s,@d,'Новый') RETURNING id_zakaz";
        cmd2.Parameters.AddWithValue("y", id_ysluga);
        cmd2.Parameters.AddWithValue("p", id_progivanie);
        cmd2.Parameters.AddWithValue("c", count_ysluga);
        cmd2.Parameters.AddWithValue("s", summa);
        cmd2.Parameters.AddWithValue("d", DateTime.Today);
        int orderId = (int)cmd2.ExecuteScalar()!;

        using var cmdP = conn.CreateCommand();
        cmdP.CommandText = @"INSERT INTO plateg (id_sotrudnik, id_progivanie, id_type_plateg, id_zakaz, date_plateg, summa)
            SELECT NULL, @pid, id_type_plateg, @zid, @dt, @sm FROM type_plateg ORDER BY id_type_plateg LIMIT 1";
        cmdP.Parameters.AddWithValue("pid", id_progivanie);
        cmdP.Parameters.AddWithValue("zid", orderId);
        cmdP.Parameters.AddWithValue("dt", DateTime.Now);
        cmdP.Parameters.AddWithValue("sm", summa);
        cmdP.ExecuteNonQuery();

        TempData["Success"] = $"Услуга заказана! Сумма: {summa:N0} ₽";
        return RedirectToAction("Index");
    }

    public IActionResult Orders()
    {
        if (HttpContext.Session.GetInt32("staff_id") == null) return RedirectToAction("Login", "Auth");
        var orders = new List<ServiceOrder>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT zo.id_zakaz, y.name_ysluga, g.name_guest||' '||g.familia,
            n.id_nomer, zo.count_ysluga, zo.summa::numeric, zo.date_zakaz, zo.statys_zakaz
            FROM zakaz_yslug zo JOIN ysluga y ON y.id_ysluga = zo.id_ysluga
            JOIN progivanie p ON p.id_progivanie = zo.id_progivanie
            JOIN guests g ON g.id_guests = p.id_guests
            JOIN nomer n ON n.id_nomer = p.id_nomer
            ORDER BY zo.id_zakaz DESC";
        using var r = cmd.ExecuteReader();
        while (r.Read())
            orders.Add(new ServiceOrder { Id = r.GetInt32(0), ServiceName = r.GetString(1),
                GuestName = r.GetString(2), RoomId = r.GetInt32(3), Count = r.GetInt32(4),
                Summa = r.GetDecimal(5), Date = r.GetDateTime(6), Status = r.IsDBNull(7) ? "" : r.GetString(7) });
        return View(orders);
    }

    private List<Service> GetServices(string? search = null, decimal? priceMin = null, decimal? priceMax = null)
    {
        var list = new List<Service>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();

        var conditions = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            conditions.Add("(name_ysluga ILIKE @search OR opisanie_ysluga ILIKE @search)");
            cmd.Parameters.AddWithValue("search", $"%{search.Trim()}%");
        }
        if (priceMin.HasValue)
        {
            conditions.Add("price::numeric >= @priceMin");
            cmd.Parameters.AddWithValue("priceMin", priceMin.Value);
        }
        if (priceMax.HasValue)
        {
            conditions.Add("price::numeric <= @priceMax");
            cmd.Parameters.AddWithValue("priceMax", priceMax.Value);
        }

        var where = conditions.Count > 0 ? "WHERE " + string.Join(" AND ", conditions) : "";
        cmd.CommandText = $"SELECT id_ysluga, name_ysluga, price::numeric, opisanie_ysluga FROM ysluga {where} ORDER BY name_ysluga";

        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add(new Service { Id = r.GetInt32(0), Name = r.GetString(1),
                Price = r.GetDecimal(2), Description = r.IsDBNull(3) ? null : r.GetString(3) });
        return list;
    }
}
