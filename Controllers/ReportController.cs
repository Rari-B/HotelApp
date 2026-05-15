using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;
using System.Globalization;
using System.Text;

namespace HotelApp.Controllers;

public class ReportController : Controller
{
    private readonly DbHelper _db;
    public ReportController(DbHelper db) => _db = db;

    private bool IsStaff() => HttpContext.Session.GetInt32("staff_id") != null;

    private static DateOnly ParseDate(string? value, DateOnly fallback)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var d))
            return d;
        return fallback;
    }

    // GET /Report
    public IActionResult Index()
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();

        using var cmd1 = conn.CreateCommand();
        cmd1.CommandText = "SELECT statys, COUNT(*) FROM progivanie GROUP BY statys";
        var bookingStats = new Dictionary<string, int>();
        using var r1 = cmd1.ExecuteReader();
        while (r1.Read()) bookingStats[r1.GetString(0)] = (int)r1.GetInt64(1);
        r1.Close();

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = "SELECT COALESCE(SUM(price::numeric),0) FROM progivanie WHERE statys = 'Завершено'";
        var revenue = (decimal)cmd2.ExecuteScalar()!;

        using var cmd3 = conn.CreateCommand();
        cmd3.CommandText = "SELECT nimer_status, COUNT(*) FROM nomer GROUP BY nimer_status";
        var roomStats = new Dictionary<string, int>();
        using var r3 = cmd3.ExecuteReader();
        while (r3.Read()) roomStats[r3.IsDBNull(0) ? "Неизвестно" : r3.GetString(0)] = (int)r3.GetInt64(1);
        r3.Close();

        using var cmd4 = conn.CreateCommand();
        cmd4.CommandText = @"SELECT p.id_progivanie, g.name_guest||' '||g.familia,
            n.id_nomer, p.date_zaezd, p.date_viesd, p.price::numeric, p.statys
            FROM progivanie p JOIN guests g ON g.id_guests = p.id_guests
            JOIN nomer n ON n.id_nomer = p.id_nomer
            ORDER BY p.id_progivanie DESC LIMIT 10";
        var recent = new List<(int, string, int, DateTime, DateTime, decimal, string)>();
        using var r4 = cmd4.ExecuteReader();
        while (r4.Read())
            recent.Add((r4.GetInt32(0), r4.GetString(1), r4.GetInt32(2),
                r4.GetDateTime(3), r4.GetDateTime(4), r4.GetDecimal(5), r4.GetString(6)));

        ViewBag.BookingStats = bookingStats;
        ViewBag.Revenue = revenue;
        ViewBag.RoomStats = roomStats;
        ViewBag.Recent = recent;
        ViewData["Title"] = "Отчёты";
        ViewData["Active"] = "report";
        return View();
    }

    // GET /Report/Occupancy
    public IActionResult Occupancy(string? date_from, string? date_to)
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = ParseDate(date_from, new DateOnly(today.Year, 1, 1));
        var to = ParseDate(date_to, today);

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT n.id_nomer, kn.nazvanie AS category, COUNT(p.id_progivanie) AS cnt
            FROM nomer n
            LEFT JOIN kategoria_nomer kn ON kn.id_kategoria_nomer = n.id_kategoria_nomer
            LEFT JOIN progivanie p
                ON p.id_nomer = n.id_nomer
                AND p.date_zaezd <= @to
                AND p.date_viesd  >= @from
            GROUP BY n.id_nomer, kn.nazvanie
            ORDER BY cnt DESC, n.id_nomer";
        cmd.Parameters.AddWithValue("from", from.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("to", to.ToDateTime(TimeOnly.MinValue));

        var data = new List<(int RoomId, string Category, long Count)>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            data.Add((r.GetInt32(0), r.IsDBNull(1) ? "—" : r.GetString(1), r.GetInt64(2)));

        ViewBag.Data = data;
        ViewBag.DateFrom = from.ToString("yyyy-MM-dd");
        ViewBag.DateTo = to.ToString("yyyy-MM-dd");
        ViewData["Title"] = "Загруженность номеров";
        return View();
    }

    // GET /Report/Revenue
    public IActionResult Revenue(string? date_from, string? date_to)
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = ParseDate(date_from, new DateOnly(today.Year, 1, 1));
        var to = ParseDate(date_to, today);

        using var conn = _db.GetConnection();

        using var cmd1 = conn.CreateCommand();
        cmd1.CommandText = @"
            SELECT COALESCE(SUM(price::numeric), 0)
            FROM progivanie
            WHERE statys = 'Завершено'
              AND date_viesd BETWEEN @from AND @to";
        cmd1.Parameters.AddWithValue("from", from.ToDateTime(TimeOnly.MinValue));
        cmd1.Parameters.AddWithValue("to", to.ToDateTime(TimeOnly.MinValue));
        var bookingsTotal = (decimal)cmd1.ExecuteScalar()!;

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = @"
            SELECT COALESCE(SUM(z.summa::numeric), 0)
            FROM zakaz_yslug z
            JOIN progivanie p ON p.id_progivanie = z.id_progivanie
            WHERE z.date_zakaz BETWEEN @from AND @to";
        cmd2.Parameters.AddWithValue("from", from.ToDateTime(TimeOnly.MinValue));
        cmd2.Parameters.AddWithValue("to", to.ToDateTime(TimeOnly.MinValue));
        var servicesTotal = (decimal)cmd2.ExecuteScalar()!;

        ViewBag.BookingsTotal = bookingsTotal;
        ViewBag.ServicesTotal = servicesTotal;
        ViewBag.Total = bookingsTotal + servicesTotal;
        ViewBag.DateFrom = from.ToString("yyyy-MM-dd");
        ViewBag.DateTo = to.ToString("yyyy-MM-dd");
        ViewData["Title"] = "Выручка";
        return View();
    }

    // GET /Report/Services
    public IActionResult Services()
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT y.name_ysluga, SUM(z.count_ysluga), SUM(z.summa::numeric)
            FROM zakaz_yslug z
            JOIN ysluga y ON y.id_ysluga = z.id_ysluga
            GROUP BY y.name_ysluga
            ORDER BY 2 DESC, 3 DESC";

        var data = new List<(string Name, long Count, decimal Revenue)>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            data.Add((r.GetString(0), r.GetInt64(1), r.GetDecimal(2)));

        ViewBag.Data = data;
        ViewData["Title"] = "Популярные услуги";
        return View();
    }

    // GET /Report/ActiveBookings
    public IActionResult ActiveBookings()
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT p.id_progivanie,
                   g.familia || ' ' || g.name_guest AS guest_name,
                   p.id_nomer,
                   kn.nazvanie,
                   p.date_zaezd,
                   p.date_viesd,
                   p.price::numeric,
                   p.statys
            FROM progivanie p
            JOIN guests g ON g.id_guests = p.id_guests
            JOIN nomer n ON n.id_nomer = p.id_nomer
            LEFT JOIN kategoria_nomer kn ON kn.id_kategoria_nomer = n.id_kategoria_nomer
            WHERE p.statys = 'Активно'
            ORDER BY p.date_zaezd";

        var data = new List<(int Id, string Guest, int Room, string Category, DateTime DateIn, DateTime DateOut, decimal Price, string Status)>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            data.Add((r.GetInt32(0), r.GetString(1), r.GetInt32(2),
                r.IsDBNull(3) ? "—" : r.GetString(3),
                r.GetDateTime(4), r.GetDateTime(5), r.GetDecimal(6), r.GetString(7)));

        ViewBag.Data = data;
        ViewData["Title"] = "Активные бронирования";
        return View();
    }

    // ── CSV exports ──────────────────────────────────────────────────────────

    private FileContentResult CsvFile(string filename, string[] headers, IEnumerable<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", headers));
        foreach (var row in rows)
            sb.AppendLine(string.Join(";", row.Select(c => $"\"{c.Replace("\"", "\"\"")}\"")));
        return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(),
            "text/csv", filename);
    }

    public IActionResult OccupancyExport(string? date_from, string? date_to)
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = ParseDate(date_from, new DateOnly(today.Year, 1, 1));
        var to = ParseDate(date_to, today);

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT n.id_nomer, kn.nazvanie, COUNT(p.id_progivanie)
            FROM nomer n
            LEFT JOIN kategoria_nomer kn ON kn.id_kategoria_nomer = n.id_kategoria_nomer
            LEFT JOIN progivanie p ON p.id_nomer = n.id_nomer
                AND p.date_zaezd <= @to AND p.date_viesd >= @from
            GROUP BY n.id_nomer, kn.nazvanie ORDER BY 3 DESC, n.id_nomer";
        cmd.Parameters.AddWithValue("from", from.ToDateTime(TimeOnly.MinValue));
        cmd.Parameters.AddWithValue("to", to.ToDateTime(TimeOnly.MinValue));

        var rows = new List<string[]>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            rows.Add([r.GetInt32(0).ToString(), r.IsDBNull(1) ? "" : r.GetString(1), r.GetInt64(2).ToString()]);

        return CsvFile("occupancy.csv", ["Номер", "Категория", "Бронирований"], rows);
    }

    public IActionResult RevenueExport(string? date_from, string? date_to)
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from = ParseDate(date_from, new DateOnly(today.Year, 1, 1));
        var to = ParseDate(date_to, today);

        using var conn = _db.GetConnection();
        using var cmd1 = conn.CreateCommand();
        cmd1.CommandText = "SELECT COALESCE(SUM(price::numeric),0) FROM progivanie WHERE statys='Завершено' AND date_viesd BETWEEN @from AND @to";
        cmd1.Parameters.AddWithValue("from", from.ToDateTime(TimeOnly.MinValue));
        cmd1.Parameters.AddWithValue("to", to.ToDateTime(TimeOnly.MinValue));
        var bt = (decimal)cmd1.ExecuteScalar()!;

        using var cmd2 = conn.CreateCommand();
        cmd2.CommandText = "SELECT COALESCE(SUM(z.summa::numeric),0) FROM zakaz_yslug z JOIN progivanie p ON p.id_progivanie=z.id_progivanie WHERE z.date_zakaz BETWEEN @from AND @to";
        cmd2.Parameters.AddWithValue("from", from.ToDateTime(TimeOnly.MinValue));
        cmd2.Parameters.AddWithValue("to", to.ToDateTime(TimeOnly.MinValue));
        var st = (decimal)cmd2.ExecuteScalar()!;

        return CsvFile("revenue.csv", ["Статья", "Сумма, руб."],
        [
            ["Бронирования (завершённые)", bt.ToString("F2")],
            ["Заказы услуг", st.ToString("F2")],
            ["Итого", (bt + st).ToString("F2")],
        ]);
    }

    public IActionResult ServicesExport()
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT y.name_ysluga, SUM(z.count_ysluga), SUM(z.summa::numeric) FROM zakaz_yslug z JOIN ysluga y ON y.id_ysluga=z.id_ysluga GROUP BY y.name_ysluga ORDER BY 2 DESC";
        var rows = new List<string[]>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            rows.Add([r.GetString(0), r.GetInt64(1).ToString(), r.GetDecimal(2).ToString("F2")]);
        return CsvFile("services.csv", ["Услуга", "Количество", "Выручка"], rows);
    }

    public IActionResult ActiveBookingsExport()
    {
        if (!IsStaff()) return RedirectToAction("Login", "Auth");
        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT p.id_progivanie, g.familia||' '||g.name_guest, p.id_nomer,
                   kn.nazvanie, p.date_zaezd, p.date_viesd, p.price::numeric, p.statys
            FROM progivanie p JOIN guests g ON g.id_guests=p.id_guests
            JOIN nomer n ON n.id_nomer=p.id_nomer
            LEFT JOIN kategoria_nomer kn ON kn.id_kategoria_nomer=n.id_kategoria_nomer
            WHERE p.statys='Активно' ORDER BY p.date_zaezd";
        var rows = new List<string[]>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            rows.Add([r.GetInt32(0).ToString(), r.GetString(1), r.GetInt32(2).ToString(),
                r.IsDBNull(3)?"":r.GetString(3), r.GetDateTime(4).ToString("dd.MM.yyyy"),
                r.GetDateTime(5).ToString("dd.MM.yyyy"), r.GetDecimal(6).ToString("F2"), r.GetString(7)]);
        return CsvFile("active_bookings.csv",
            ["ID", "Гость", "Номер", "Категория", "Заезд", "Выезд", "Цена", "Статус"], rows);
    }
}
