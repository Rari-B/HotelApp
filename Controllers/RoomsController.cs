using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;
using HotelApp.Models;

namespace HotelApp.Controllers;

public class RoomsController : Controller
{
    private readonly DbHelper _db;
    public RoomsController(DbHelper db) => _db = db;

    public IActionResult Index(int? category, decimal? priceMin, decimal? priceMax)
    {
        bool isStaff = HttpContext.Session.GetInt32("staff_id") != null;
        bool isGuest = HttpContext.Session.GetInt32("guest_id") != null;
        if (!isStaff && !isGuest) return RedirectToAction("Login", "Auth");

        var rooms = new List<Room>();
        var categories = GetCategories();

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();

        var where = new List<string>();
        if (category.HasValue) where.Add("n.id_kategoria_nomer = @cat");
        if (priceMin.HasValue) where.Add("n.price_sytki::numeric >= @pmin");
        if (priceMax.HasValue) where.Add("n.price_sytki::numeric <= @pmax");

        var whereStr = where.Count > 0 ? "WHERE " + string.Join(" AND ", where) : "";
        cmd.CommandText = $@"SELECT n.id_nomer, k.nazvanie, k.opisanie,
            n.price_sytki::numeric, n.nimer_status, n.id_kategoria_nomer
            FROM nomer n JOIN kategoria_nomer k ON k.id_kategoria_nomer = n.id_kategoria_nomer
            {whereStr} ORDER BY n.id_nomer";

        if (category.HasValue) cmd.Parameters.AddWithValue("cat", category.Value);
        if (priceMin.HasValue) cmd.Parameters.AddWithValue("pmin", priceMin.Value);
        if (priceMax.HasValue) cmd.Parameters.AddWithValue("pmax", priceMax.Value);

        using var r = cmd.ExecuteReader();
        while (r.Read())
            rooms.Add(new Room
            {
                Id = r.GetInt32(0), Category = r.GetString(1),
                Description = r.IsDBNull(2) ? null : r.GetString(2),
                Price = r.GetDecimal(3), Status = r.IsDBNull(4) ? "" : r.GetString(4),
                CategoryId = r.GetInt32(5)
            });

        ViewBag.IsStaff = isStaff;
        ViewBag.Categories = categories;
        ViewBag.Today = DateTime.Today.ToString("yyyy-MM-dd");
        return View(rooms);
    }

    [HttpPost]
    public IActionResult BookRoom(int id_nomer, string date_zaezd, string date_viesd)
    {
        int? guestId = HttpContext.Session.GetInt32("guest_id");
        if (guestId == null) return RedirectToAction("Login", "Auth");

        var dIn = DateTime.Parse(date_zaezd);
        var dOut = DateTime.Parse(date_viesd);
        if (dOut <= dIn) { TempData["Error"] = "Дата выезда должна быть позже заезда."; return RedirectToAction("Index"); }

        int nights = (dOut - dIn).Days;

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"SELECT n.price_sytki::numeric FROM nomer n
            WHERE n.id_nomer = @id
              AND NOT EXISTS (
                SELECT 1 FROM progivanie p
                WHERE p.id_nomer = n.id_nomer
                  AND p.statys = 'Активно'
                  AND p.date_zaezd < @dOut
                  AND p.date_viesd > @dIn
              )";
        cmd.Parameters.AddWithValue("id", id_nomer);
        cmd.Parameters.AddWithValue("dIn", dIn);
        cmd.Parameters.AddWithValue("dOut", dOut);
        using var r = cmd.ExecuteReader();
        if (!r.Read())
        { TempData["Error"] = "Номер недоступен на выбранные даты."; return RedirectToAction("Index"); }
        decimal total = r.GetDecimal(0) * nights;
        r.Close();

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = @"INSERT INTO progivanie (id_guests, id_nomer, date_zaezd, date_viesd, price, statys)
            VALUES (@g,@n,@di,@do,@p,'Активно') RETURNING id_progivanie";
        cmd2.Parameters.AddWithValue("g", guestId.Value);
        cmd2.Parameters.AddWithValue("n", id_nomer);
        cmd2.Parameters.AddWithValue("di", dIn);
        cmd2.Parameters.AddWithValue("do", dOut);
        cmd2.Parameters.AddWithValue("p", total);
        int bookingId = (int)cmd2.ExecuteScalar()!;

        using var cmdP = conn.CreateCommand();
        cmdP.CommandText = @"INSERT INTO plateg (id_sotrudnik, id_progivanie, id_type_plateg, date_plateg, summa)
            SELECT NULL, @pid, id_type_plateg, @dt, @sm FROM type_plateg ORDER BY id_type_plateg LIMIT 1";
        cmdP.Parameters.AddWithValue("pid", bookingId);
        cmdP.Parameters.AddWithValue("dt", DateTime.Now);
        cmdP.Parameters.AddWithValue("sm", total);
        cmdP.ExecuteNonQuery();

        using var cmd3 = conn.CreateCommand();
        cmd3.CommandText = "UPDATE nomer SET nimer_status = 'Занят' WHERE id_nomer = @id";
        cmd3.Parameters.AddWithValue("id", id_nomer);
        cmd3.ExecuteNonQuery();

        TempData["Success"] = $"Номер забронирован! Стоимость: {total:N0} ₽ за {nights} ночей.";
        return RedirectToAction("Index", "Bookings");
    }

    private List<(int, string)> GetCategories()
    {
        var list = new List<(int, string)>();
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_kategoria_nomer, nazvanie FROM kategoria_nomer ORDER BY nazvanie";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1)));
        return list;
    }
}
