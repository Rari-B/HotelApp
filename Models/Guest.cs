namespace HotelApp.Models;

public class Guest
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Familia { get; set; } = "";
    public string? Otchestvo { get; set; }
    public string Phone { get; set; } = "";
    public string Email { get; set; } = "";
    public string? PassportSeries { get; set; }
    public string? PassportNumber { get; set; }
    public string? Avatar { get; set; }
}

public class Staff
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Familia { get; set; } = "";
    public string? Otchestvo { get; set; }
    public string? Phone { get; set; }
    public int IdDolgnost { get; set; }
    public int IdPrava { get; set; }
    public string DolgnostName { get; set; } = "";
    public string PravaName { get; set; } = "";
}

public class Room
{
    public int Id { get; set; }
    public string Category { get; set; } = "";
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public string Status { get; set; } = "";
    public int CategoryId { get; set; }
}

public class Booking
{
    public int Id { get; set; }
    public int GuestId { get; set; }
    public string GuestName { get; set; } = "";
    public int RoomId { get; set; }
    public string Category { get; set; } = "";
    public DateTime DateIn { get; set; }
    public DateTime DateOut { get; set; }
    public decimal Price { get; set; }
    public string Status { get; set; } = "";
}

public class Service
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public string? Description { get; set; }
}

public class ServiceOrder
{
    public int Id { get; set; }
    public string ServiceName { get; set; } = "";
    public string GuestName { get; set; } = "";
    public int RoomId { get; set; }
    public int Count { get; set; }
    public decimal Summa { get; set; }
    public DateTime Date { get; set; }
    public string Status { get; set; } = "";
}
