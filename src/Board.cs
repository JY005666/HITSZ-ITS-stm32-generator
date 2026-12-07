using System;
using System.Collections.Generic;
using System.Linq;

internal enum PeripheralKind { Serial, Timer, Pwm, Can, I2c, Spi }

internal sealed class PinRoute
{
    internal readonly string[] Pins;
    internal readonly int Channel;
    internal readonly string Remap;

    internal PinRoute(string pins, int channel = 0, string remap = "")
    {
        Pins = pins.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        Channel = channel;
        Remap = remap;
    }

    internal string Display
    {
        get
        {
            if (Pins.Length == 0) return "内部时钟";
            string pins = String.Join(" / ", Pins.Select(pin => pin.Split('-')[0]));
            return Channel > 0 ? "CH" + Channel + " · " + pins : pins;
        }
    }
}

internal sealed class Peripheral
{
    internal readonly PeripheralKind Kind;
    internal readonly string Instance;
    internal readonly int Alternate;
    internal readonly PinRoute[] Routes;

    internal Peripheral(PeripheralKind kind, string instance, int alternate, params PinRoute[] routes)
    {
        Kind = kind;
        Instance = instance;
        Alternate = alternate;
        Routes = routes.Length == 0 ? new[] { new PinRoute("") } : routes;
    }

    internal string Label { get { return Kind == PeripheralKind.Pwm ? Instance + " PWM" : Instance; } }
    internal string ClockInstance { get { return Instance == "CAN" ? "CAN1" : Instance; } }
}

internal sealed class Board
{
    internal static readonly Board F103 = new Board("STM32F103C8T6", 64, false, new[] { 8 });
    internal static readonly Board F407 = new Board("STM32F407VET6", 512, true, new[] { 8, 25 });
    internal static readonly Board F407VG = new Board("STM32F407VGT6", 1024, true, new[] { 8, 25 });
    internal readonly string Id;
    internal readonly int FlashKiB;
    internal readonly bool IsF4;
    internal readonly int[] CrystalOptions;
    internal readonly List<Peripheral> Options = new List<Peripheral>();
    internal readonly string[] ReservedPins;

    private Board(string id, int flashKiB, bool isF4, int[] crystalOptions)
    {
        Id = id;
        FlashKiB = flashKiB;
        IsF4 = isF4;
        CrystalOptions = crystalOptions;
        ReservedPins = isF4 ? new[] { "PA13", "PA14", "PH0-OSC_IN", "PH1-OSC_OUT" } :
            new[] { "PA13", "PA14", "PD0-OSC_IN", "PD1-OSC_OUT", "PC13-TAMPER-RTC" };
        if (isF4) AddF407(); else AddF103();
    }

    public override string ToString() { return Id; }

    internal Board Template { get { return IsF4 ? F407 : F103; } }
    internal string CubeMxId { get { return Id.Substring(0, Id.Length - 1) + "x"; } }
    internal string Family { get { return IsF4 ? "f4" : "f1"; } }
    internal int SystemClock { get { return IsF4 ? 168 : 72; } }

    internal int TimerClock(string timer)
    {
        if (!IsF4) return 72;
        return new[] { "TIM1", "TIM8", "TIM9", "TIM10", "TIM11" }.Contains(timer) ? 168 : 84;
    }

    private void Add(PeripheralKind type, string instance, int alternate, params string[] routes)
    {
        Options.Add(new Peripheral(type, instance, alternate, routes.Select(route =>
        {
            string[] parts = route.Split('|');
            return new PinRoute(parts[0], 0, parts.Length > 1 ? parts[1] : "");
        }).ToArray()));
    }

    private void Pwm(int timer, int alternate, params string[] routes)
    {
        Options.Add(new Peripheral(PeripheralKind.Pwm, "TIM" + timer, alternate, routes.Select(route =>
        {
            string[] parts = route.Split('|');
            return new PinRoute(parts[0], Int32.Parse(parts[1]), parts.Length > 2 ? parts[2] : "");
        }).ToArray()));
    }

    private void Timers(int count)
    {
        for (int timer = 1; timer <= count; timer++)
            Options.Add(new Peripheral(PeripheralKind.Timer, "TIM" + timer, 0));
    }

    private void AddF103()
    {
        Add(PeripheralKind.Serial, "USART1", 0, "PA9 PA10", "PB6 PB7|USART1_ENABLE");
        Add(PeripheralKind.Serial, "USART2", 0, "PA2 PA3");
        Add(PeripheralKind.Serial, "USART3", 0, "PB10 PB11");
        Timers(4);
        Pwm(1, 0, "PA8|1", "PA9|2", "PA10|3", "PA11|4");
        Pwm(2, 0, "PA0-WKUP|1", "PA1|2", "PA2|3", "PA3|4");
        Pwm(3, 0, "PA6|1", "PA7|2", "PB0|3", "PB1|4");
        Pwm(4, 0, "PB6|1", "PB7|2", "PB8|3", "PB9|4");
        Add(PeripheralKind.Can, "CAN", 0, "PA11 PA12", "PB8 PB9|CAN1_2");
        Add(PeripheralKind.I2c, "I2C1", 0, "PB6 PB7", "PB8 PB9|I2C1_ENABLE");
        Add(PeripheralKind.I2c, "I2C2", 0, "PB10 PB11");
        Add(PeripheralKind.Spi, "SPI1", 0, "PA5 PA6 PA7", "PB3 PB4 PB5|SPI1_ENABLE");
        Add(PeripheralKind.Spi, "SPI2", 0, "PB13 PB14 PB15");
    }

    private void AddF407()
    {
        Add(PeripheralKind.Serial, "USART1", 7, "PA9 PA10", "PB6 PB7");
        Add(PeripheralKind.Serial, "USART2", 7, "PA2 PA3", "PD5 PD6");
        Add(PeripheralKind.Serial, "USART3", 7, "PD8 PD9", "PB10 PB11", "PC10 PC11");
        Add(PeripheralKind.Serial, "UART4", 8, "PA0-WKUP PA1", "PC10 PC11");
        Add(PeripheralKind.Serial, "UART5", 8, "PC12 PD2");
        Add(PeripheralKind.Serial, "USART6", 8, "PC6 PC7");
        Timers(14);
        Pwm(1, 1, "PE9|1", "PA8|1", "PE11|2", "PE13|3", "PE14|4");
        Pwm(2, 1, "PA15|1", "PA0-WKUP|1", "PA5|1", "PA1|2", "PB3|2", "PA2|3", "PA3|4");
        Pwm(3, 2, "PA6|1", "PB4|1", "PC6|1", "PA7|2", "PB5|2", "PB0|3", "PC8|3", "PB1|4");
        Pwm(4, 2, "PD12|1", "PD13|2", "PD14|3", "PD15|4", "PB6|1");
        Pwm(5, 2, "PA0-WKUP|1", "PA1|2", "PA2|3", "PA3|4");
        Pwm(8, 3, "PC8|3", "PC6|1", "PC7|2", "PC9|4");
        Pwm(9, 3, "PE5|1", "PE6|2", "PA2|1", "PA3|2");
        Pwm(10, 3, "PB8|1");
        Pwm(11, 3, "PB9|1");
        Pwm(12, 9, "PB14|1", "PB15|2");
        Pwm(13, 9, "PA6|1");
        Pwm(14, 9, "PA7|1");
        Add(PeripheralKind.Can, "CAN1", 9, "PA11 PA12", "PD0 PD1", "PB8 PB9");
        Add(PeripheralKind.Can, "CAN2", 9, "PB12 PB13", "PB12 PB6", "PB5 PB13", "PB5 PB6");
        Add(PeripheralKind.I2c, "I2C1", 4, "PB6 PB7", "PB8 PB9");
        Add(PeripheralKind.I2c, "I2C2", 4, "PB10 PB11");
        Add(PeripheralKind.I2c, "I2C3", 4, "PA8 PC9");
        Add(PeripheralKind.Spi, "SPI1", 5, "PA5 PA6 PA7", "PA5 PB4 PA7", "PA5 PB4 PB5", "PB3 PB4 PB5", "PB3 PB4 PA7");
        Add(PeripheralKind.Spi, "SPI2", 5, "PB13 PB14 PB15", "PB13 PC2 PC3", "PB10 PC2 PC3", "PB10 PB14 PB15");
        Add(PeripheralKind.Spi, "SPI3", 6, "PC10 PC11 PC12", "PC10 PC11 PB5", "PB3 PB4 PB5", "PB3 PC11 PC12");
    }

    internal Dictionary<Peripheral, PinRoute> Resolve(IEnumerable<Peripheral> options)
    {
        var added = options.Distinct().ToArray();
        if (added.Any(option => !Options.Contains(option))) throw new ArgumentException("外设与芯片型号不匹配。");
        var routes = new Dictionary<Peripheral, PinRoute>();
        return Assign(added, new HashSet<string>(ReservedPins), routes) ? routes : null;
    }

    private static bool Assign(Peripheral[] pending, HashSet<string> used, Dictionary<Peripheral, PinRoute> routes)
    {
        if (pending.Length == 0) return true;
        Peripheral next = null;
        PinRoute[] shortest = null;
        foreach (var option in pending)
        {
            PinRoute[] available = option.Routes.Where(route => !route.Pins.Any(used.Contains)).ToArray();
            if (available.Length == 0) return false;
            if (shortest == null || available.Length < shortest.Length)
            {
                next = option;
                shortest = available;
            }
        }

        var rest = pending.Where(option => option != next).ToArray();
        foreach (PinRoute route in shortest)
        {
            routes.Add(next, route);
            used.UnionWith(route.Pins);
            if (Assign(rest, used, routes)) return true;
            used.ExceptWith(route.Pins);
            routes.Remove(next);
        }
        return false;
    }
}
