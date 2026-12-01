using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

// ===================================================================
// 1. ТВОЯ ООП-ЛОГІКА (БЕЗ ЗМІН, ЩОБ ПРАЦЮВАЛИ ВСІ ТЕСТИ)
// ===================================================================
public interface ILogger
{
    void LogInfo(string message);
    void LogWarning(string message);
    void LogError(string message);
}

public class FileLogger : ILogger
{
    private readonly string _logFilePath;

    public FileLogger(string logFilePath)
    {
        _logFilePath = logFilePath;
        File.AppendAllText(_logFilePath, $"\n[{DateTime.Now}] --- ЗАПУСК ВЕБ-СИСТЕМИ ---\n");
    }

    public void LogInfo(string message) => WriteLog("INFO", message);
    public void LogWarning(string message) => WriteLog("WARN", message);
    public void LogError(string message) => WriteLog("ERROR", message);

    private void WriteLog(string level, string message)
    {
        string logEntry = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}";
        Console.WriteLine(logEntry);
        File.AppendAllText(_logFilePath, logEntry + Environment.NewLine);
    }
}

public interface IPassenger
{
    string Name { get; }
    bool HasPaid { get; }
    bool IsFareEvader { get; }
    bool HasBaggage { get; }
    Ticket? CurrentTicket { get; }

    decimal CalculateFare(decimal baseFare);
    string GetCategoryName();
    decimal GetBaggageFee();
    void Pay(Ticket ticket);
    void SimulateFareEvasion();
    void DisplayInfo(ILogger logger);
}

public class BusOvercrowdedException : Exception
{
    public BusOvercrowdedException(string message) : base(message) { }
}

public abstract class Passenger : IPassenger
{
    private string _name = string.Empty;

    public string Name
    {
        get => _name;
        protected set { _name = string.IsNullOrWhiteSpace(value) ? "Невідомий пасажир" : value.Trim(); }
    }

    public bool HasPaid { get; private set; }
    public bool IsFareEvader { get; private set; }
    public bool HasBaggage { get; }
    public Ticket? CurrentTicket { get; private set; }

    protected Passenger(string name, bool hasBaggage = false)
    {
        Name = name;
        HasBaggage = hasBaggage;
        HasPaid = false;
        IsFareEvader = false;
        CurrentTicket = null;
    }

    public abstract decimal CalculateFare(decimal baseFare);
    public abstract string GetCategoryName();
    public decimal GetBaggageFee() => HasBaggage ? 20m : 0m;

    public void Pay(Ticket ticket)
    {
        CurrentTicket = ticket;
        HasPaid = true;
        IsFareEvader = false;
    }

    public void SimulateFareEvasion()
    {
        HasPaid = false;
        IsFareEvader = true;
        CurrentTicket = null;
    }

    public virtual void DisplayInfo(ILogger logger)
    {
        string status = (HasPaid && CurrentTicket != null)
            ? $"Оплачено ({CurrentTicket.Price:F2} грн)"
            : "Не оплачено (Безбілетник)";
        string baggageInfo = HasBaggage ? " | З багажем" : "";
        logger.LogInfo($"[Пасажир] {Name} | {GetCategoryName()}{baggageInfo} | {status}");
    }
}

public class StandardPassenger : Passenger
{
    public StandardPassenger(string name, bool hasBaggage) : base(name, hasBaggage) { }
    public override decimal CalculateFare(decimal baseFare) => baseFare + GetBaggageFee();
    public override string GetCategoryName() => "Звичайний";
}

public class StudentPassenger : Passenger
{
    public StudentPassenger(string name, bool hasBaggage) : base(name, hasBaggage) { }
    public override decimal CalculateFare(decimal baseFare) => (baseFare * 0.5m) + GetBaggageFee();
    public override string GetCategoryName() => "Студентський";
}

public class SeniorPassenger : Passenger
{
    public SeniorPassenger(string name, bool hasBaggage) : base(name, hasBaggage) { }
    public override decimal CalculateFare(decimal baseFare) => 0m + GetBaggageFee();
    public override string GetCategoryName() => "Пільговий";
}

public class Ticket
{
    public string PassengerName { get; }
    public decimal Price { get; }
    public string TariffType { get; }
    public DateTime IssuedAt { get; }

    public Ticket(string passengerName, decimal price, string tariffType)
    {
        PassengerName = passengerName;
        Price = price < 0 ? 0 : price;
        TariffType = tariffType;
        IssuedAt = DateTime.Now;
    }
}

public class BusStop
{
    public string Name { get; }
    private readonly Queue<IPassenger> _waitingQueue = new();

    public BusStop(string name)
    {
        Name = string.IsNullOrWhiteSpace(name) ? "Невідома зупинка" : name.Trim();
    }

    public void AddPassenger(IPassenger passenger) => _waitingQueue.Enqueue(passenger);
    public bool HasPassengers => _waitingQueue.Count > 0;
    public IPassenger GetNextPassenger() => _waitingQueue.Dequeue();
}

public class Bus
{
    private readonly List<IPassenger> _passengers = new();
    private readonly List<Ticket> _ticketHistory = new();
    private decimal _revenue;
    private readonly ILogger _logger;

    public int Capacity { get; }
    public decimal BaseFare { get; }
    public decimal Revenue => _revenue;
    public int TotalPassengersServed => _ticketHistory.Count;
    public IReadOnlyList<IPassenger> Passengers => _passengers.AsReadOnly();
    public BusStop? CurrentStop { get; private set; }

    public Bus(int capacity, decimal baseFare, ILogger logger)
    {
        Capacity = capacity > 0 ? capacity : 10;
        BaseFare = baseFare >= 0 ? baseFare : 0m;
        _logger = logger;
    }

    private Ticket IssueTicket(IPassenger passenger)
    {
        return new Ticket(passenger.Name, passenger.CalculateFare(BaseFare), passenger.GetCategoryName());
    }

    public void ArriveAtStop(BusStop stop)
    {
        CurrentStop = stop;
        _logger.LogInfo($"Автобус прибув на зупинку: \"{CurrentStop.Name}\"");
    }

    public void Board(IPassenger passenger)
    {
        if (_passengers.Count >= Capacity)
        {
            throw new BusOvercrowdedException($"Автобус ПЕРЕПОВНЕНИЙ! Місць: {_passengers.Count}/{Capacity}.");
        }

        if (passenger.IsFareEvader)
        {
            _passengers.Add(passenger);
            _logger.LogWarning($"{passenger.Name} прослизнув у салон БЕЗ ОПЛАТИ!");
            return;
        }

        Ticket ticket = IssueTicket(passenger);
        passenger.Pay(ticket);
        _passengers.Add(passenger);
        _ticketHistory.Add(ticket);
        _revenue += ticket.Price;

        _logger.LogInfo($"{passenger.Name} сів у автобус. Видано квиток: {ticket.Price:F2} грн.");
    }

    public void AutoExit(int count)
    {
        if (count <= 0 || _passengers.Count == 0) return;

        _logger.LogInfo($"[АЛГОРИТМ ВИСАДКИ] Автоматична висадка {count} пасажирів.");

        var exitingPassengers = _passengers
            .OrderBy(p => p is SeniorPassenger ? 1 : p is StudentPassenger ? 2 : 3)
            .Take(count)
            .ToList();

        foreach (var p in exitingPassengers)
        {
            _passengers.Remove(p);
            _logger.LogInfo($"{p.Name} ({p.GetCategoryName()}) вийшов(-ла) з автобуса.");
        }
    }

    public int InspectPassengers()
    {
        _logger.LogInfo("[КОНТРОЛЬ] Контролер зайшов у салон для перевірки квитків...");
        if (_passengers.Count == 0) return 0;

        int validCount = 0;
        int fineCount = 0;
        foreach (var passenger in _passengers)
        {
            if (passenger.HasPaid && passenger.CurrentTicket != null)
            {
                _logger.LogInfo($"  [OK] {passenger.Name} — квиток дійсний ({passenger.CurrentTicket.TariffType}).");
                validCount++;
            }
            else
            {
                _logger.LogError($"  [ШТРАФ] {passenger.Name} — КВИТОК ВІДСУТНІЙ! Виписано штраф безбілетнику.");
                fineCount++;
            }
        }
        _logger.LogInfo($"  Перевірку завершено: з квитками — {validCount}, штрафів виписано — {fineCount}.");
        return fineCount;
    }

    public void ExportReportToFile(string filePath)
    {
        using StreamWriter writer = new StreamWriter(filePath, false, System.Text.Encoding.UTF8);
        writer.WriteLine($"Звіт маршруту | Квитків: {TotalPassengersServed} | Виторг: {_revenue:F2} грн");
        foreach (var ticket in _ticketHistory)
            writer.WriteLine($"- {ticket.PassengerName} | {ticket.TariffType} | {ticket.Price:F2} грн");
        _logger.LogInfo($"Фінальний звіт збережено у файл: {filePath}");
    }
}

// ===================================================================
// 2. DTO-МОДЕЛІ ДЛЯ ОБМІНУ JSON МІЖ КЛІЄНТОМ (JS) ТА СЕРВЕРОМ (C#)
// ===================================================================
public record InitBusRequest(int Capacity, decimal BaseFare);
public record BoardRequest(string Name, string Category, bool HasBaggage, bool IsFareEvader);
public record ExitRequest(int Count);

// ===================================================================
// 3. ВЕБ-СЕРВЕР (ASP.NET CORE MINIMAL API)
// ===================================================================
public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Services.AddCors();

        var app = builder.Build();
        app.UseCors(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
        
        // Дозволяємо серверу автоматично відкривати wwwroot/index.html
        app.UseDefaultFiles();
        app.UseStaticFiles();

        ILogger logger = new FileLogger("bus_log.txt");
        Bus bus = new Bus(capacity: 5, baseFare: 30m, logger);

        // Допоміжна функція для формування стану автобуса у JSON
        object GetBusState(string message, bool isError = false) => new
        {
            message,
            isError,
            capacity = bus.Capacity,
            baseFare = bus.BaseFare,
            revenue = bus.Revenue,
            totalServed = bus.TotalPassengersServed,
            passengers = bus.Passengers.Select(p => new
            {
                name = p.Name,
                category = p.GetCategoryName(),
                hasBaggage = p.HasBaggage,
                hasPaid = p.HasPaid,
                price = p.CurrentTicket?.Price ?? 0m
            })
        };

        // 1. Отримати поточний стан автобуса
        app.MapGet("/api/status", () => Results.Ok(GetBusState("Дані завантажено")));

        // 2. Створити новий автобус (місткість + базовий тариф)
        app.MapPost("/api/init", (InitBusRequest req) =>
        {
            bus = new Bus(req.Capacity, req.BaseFare, logger);
            logger.LogInfo($"Створено новий автобус: місткість {bus.Capacity}, тариф {bus.BaseFare} грн.");
            return Results.Ok(GetBusState($"Автобус на {bus.Capacity} місць готовий до рейсу!"));
        });

        // 3. Посадка пасажира (з обробкою BusOvercrowdedException)
        app.MapPost("/api/board", (BoardRequest req) =>
        {
            IPassenger passenger = req.Category switch
            {
                "student" => new StudentPassenger(req.Name, req.HasBaggage),
                "senior" => new SeniorPassenger(req.Name, req.HasBaggage),
                _ => new StandardPassenger(req.Name, req.HasBaggage)
            };

            if (req.IsFareEvader)
            {
                passenger.SimulateFareEvasion();
            }

            try
            {
                bus.Board(passenger);
                string msg = req.IsFareEvader
                    ? $"⚠️ {passenger.Name} прослизнув без квитка!"
                    : $"✅ {passenger.Name} оплатив {passenger.CurrentTicket!.Price:F2} грн.";
                return Results.Ok(GetBusState(msg));
            }
            catch (BusOvercrowdedException ex)
            {
                logger.LogError(ex.Message);
                return Results.BadRequest(GetBusState($"🚨 {ex.Message}", isError: true));
            }
        });

        // 4. Пріоритетна висадка пасажирів (LINQ)
        app.MapPost("/api/exit", (ExitRequest req) =>
        {
            int before = bus.Passengers.Count;
            bus.AutoExit(req.Count);
            int exited = before - bus.Passengers.Count;
            return Results.Ok(GetBusState($"🚪 Висаджено пасажирів (за пріоритетом): {exited}"));
        });

        // 5. Перевірка контролером
        app.MapPost("/api/inspect", () =>
        {
            int fines = bus.InspectPassengers();
            string msg = fines > 0
                ? $"🔴 Контроль виявив безбілетників! Виписано штрафів: {fines}."
                : "🟢 Контроль завершено: усі пасажири з квитками!";
            return Results.Ok(GetBusState(msg, isError: fines > 0));
        });

        // 6. Зберегти звіт у файл
        app.MapPost("/api/report", () =>
        {
            bus.ExportReportToFile("report.txt");
            return Results.Ok(GetBusState("💾 Звіт успішно збережено у файл report.txt на сервері!"));
        });

        app.Run("http://localhost:5000");
    }
}