using Microsoft.AspNetCore.Mvc;
using HotelApp.Data;

namespace HotelApp.Controllers;

public class StaffController : Controller
{
    private readonly DbHelper _db;
    public StaffController(DbHelper db) => _db = db;

    private bool IsAdmin()
    {
        // Считаем любого залогиненного сотрудника администратором.
        // Если нужна проверка по prava_dostupa — расширьте здесь.
        return HttpContext.Session.GetInt32("staff_id") != null;
    }

    // GET /Staff
    public IActionResult Index()
    {
        if (!IsAdmin()) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT s.id_sotrudnik, s.name_sotrudnik, s.familia, s.otchestvo,
                   s.number, d.name_dolgnost, p.nazvanie
            FROM sotrudnik s
            JOIN dolgnost d ON d.id_dolgnost = s.id_dolgnost
            JOIN prava_dostupa p ON p.id_prava_dostupa = s.id_prava_dostupa
            ORDER BY s.familia, s.name_sotrudnik";

        var list = new List<(int Id, string Name, string Familia, string? Otchestvo, string Phone, string Position, string Access)>();
        using var r = cmd.ExecuteReader();
        while (r.Read())
            list.Add((r.GetInt32(0), r.GetString(1), r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3),
                r.GetString(4), r.GetString(5), r.GetString(6)));
        r.Close();

        ViewBag.StaffList = list;
        ViewBag.Positions = GetPositions(conn);
        ViewBag.AccessRights = GetAccessRights(conn);
        ViewData["Title"] = "Сотрудники";
        ViewData["Active"] = "staff";
        return View();
    }

    // POST /Staff/Update
    [HttpPost]
    public IActionResult Update(int id_sotrudnik, int id_dolgnost, int id_prava_dostupa, string number)
    {
        if (!IsAdmin()) return RedirectToAction("Login", "Auth");

        try
        {
            using var conn = _db.GetConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE sotrudnik
                SET id_dolgnost = @d, id_prava_dostupa = @p, number = @n
                WHERE id_sotrudnik = @id";
            cmd.Parameters.AddWithValue("d", id_dolgnost);
            cmd.Parameters.AddWithValue("p", id_prava_dostupa);
            cmd.Parameters.AddWithValue("n", number);
            cmd.Parameters.AddWithValue("id", id_sotrudnik);
            cmd.ExecuteNonQuery();
            TempData["Success"] = "Данные сотрудника обновлены.";
        }
        catch (Exception ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction("Index");
    }

    // POST /Staff/Delete
    [HttpPost]
    public IActionResult Delete(int id_sotrudnik)
    {
        if (!IsAdmin()) return RedirectToAction("Login", "Auth");

        using var conn = _db.GetConnection();
        using var chk = conn.CreateCommand();

        chk.CommandText = "SELECT 1 FROM progivanie WHERE id_sotrudnik = @id LIMIT 1";
        chk.Parameters.AddWithValue("id", id_sotrudnik);
        if (chk.ExecuteScalar() != null)
        { TempData["Error"] = "Нельзя удалить: есть связанные бронирования."; return RedirectToAction("Index"); }

        chk.CommandText = "SELECT 1 FROM plateg WHERE id_sotrudnik = @id LIMIT 1";
        if (chk.ExecuteScalar() != null)
        { TempData["Error"] = "Нельзя удалить: есть связанные платежи."; return RedirectToAction("Index"); }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM sotrudnik WHERE id_sotrudnik = @id";
        cmd.Parameters.AddWithValue("id", id_sotrudnik);
        cmd.ExecuteNonQuery();
        TempData["Success"] = "Сотрудник удалён.";
        return RedirectToAction("Index");
    }

    private List<(int, string)> GetPositions(Npgsql.NpgsqlConnection conn)
    {
        var list = new List<(int, string)>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_dolgnost, name_dolgnost FROM dolgnost ORDER BY name_dolgnost";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1)));
        return list;
    }

    private List<(int, string)> GetAccessRights(Npgsql.NpgsqlConnection conn)
    {
        var list = new List<(int, string)>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id_prava_dostupa, nazvanie FROM prava_dostupa ORDER BY nazvanie";
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add((r.GetInt32(0), r.GetString(1)));
        return list;
    }
}
