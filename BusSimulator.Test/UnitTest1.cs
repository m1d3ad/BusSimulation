using Xunit;
using System;

public class BusTests
{
    private class DummyLogger : ILogger
    {
        public void LogInfo(string message) { }
        public void LogWarning(string message) { }
        public void LogError(string message) { }
    }

    [Fact]
    public void StandardPassenger_CalculateFare_WithoutBaggage_ReturnsBaseFare()
    {
        var passenger = new StandardPassenger("Іван", hasBaggage: false);
        decimal fare = passenger.CalculateFare(50m);
        Assert.Equal(50m, fare);
    }

    [Fact]
    public void StudentPassenger_CalculateFare_WithBaggage_ReturnsHalfPricePlusBaggage()
    {
        var passenger = new StudentPassenger("Анна", hasBaggage: true);
        decimal fare = passenger.CalculateFare(50m);
        Assert.Equal(45m, fare);
    }

    [Fact]
    public void SeniorPassenger_CalculateFare_OnlyBaggageFee()
    {
        var passenger = new SeniorPassenger("Петро", hasBaggage: true);
        decimal fare = passenger.CalculateFare(50m);
        Assert.Equal(20m, fare);
    }

    [Fact]
    public void Bus_Boarding_ThrowsException_WhenOvercrowded()
    {
        var logger = new DummyLogger();
        var bus = new Bus(capacity: 1, baseFare: 10m, logger);

        bus.Board(new StandardPassenger("P1", false));

        Assert.Throws<BusOvercrowdedException>(() =>
        {
            bus.Board(new StandardPassenger("P2", false));
        });
    }

    [Fact]
    public void Bus_AutoExit_UsesPriorityAlgorithm()
    {
        var logger = new DummyLogger();
        var bus = new Bus(capacity: 10, baseFare: 10m, logger);

        bus.Board(new StandardPassenger("Звичайний", false));
        bus.Board(new SeniorPassenger("Пільговик", false));
        bus.Board(new StudentPassenger("Студент", false));

        bus.AutoExit(1);

        Assert.Equal(2, bus.Passengers.Count);
        Assert.DoesNotContain(bus.Passengers, p => p.Name == "Пільговик");
    }

    [Fact]
    public void Passenger_FareEvasion_DetectedByInspector_AndIssuesFine()
    {
        var logger = new DummyLogger();
        var bus = new Bus(capacity: 5, baseFare: 20m, logger);

        var honestPassenger = new StandardPassenger("Чесний", false);
        var fareEvader = new StandardPassenger("Заєць", false);
        fareEvader.SimulateFareEvasion();

        bus.Board(honestPassenger);
        bus.Board(fareEvader);

        int finesIssued = bus.InspectPassengers();

        Assert.True(honestPassenger.HasPaid);
        Assert.False(fareEvader.HasPaid);
        Assert.Equal(1, finesIssued);
        Assert.Equal(20m, bus.Revenue);
    }

    [Fact]
    public void Bus_Board_IncreasesRevenueAndTotalServed_ForPayingPassengers()
    {
        var logger = new DummyLogger();
        var bus = new Bus(capacity: 5, baseFare: 30m, logger);

        bus.Board(new StandardPassenger("Олег", false));
        bus.Board(new StudentPassenger("Марія", false));

        Assert.Equal(45m, bus.Revenue);
        Assert.Equal(2, bus.TotalPassengersServed);
    }
}
