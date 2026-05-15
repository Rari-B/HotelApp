using Npgsql;

namespace HotelApp.Data;

public class DbHelper
{
    private readonly string _connStr;

    public DbHelper(IConfiguration config)
    {
        _connStr = config.GetConnectionString("DefaultConnection")!;
    }

    public NpgsqlConnection GetConnection()
    {
        var conn = new NpgsqlConnection(_connStr);
        conn.Open();
        return conn;
    }
}
