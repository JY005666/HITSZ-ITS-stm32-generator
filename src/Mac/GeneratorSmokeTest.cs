using System;
using System.IO;
using System.Linq;

namespace ItsStm32.Mac;

internal static class GeneratorSmokeTest
{
    internal static int Run(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Expected --smoke-test <absolute output directory>.");
        foreach (Board model in GeneratorSession.Boards)
        {
            var session = new GeneratorSession { Model = model, Category = PeripheralKind.Can, Crystal = model.CrystalOptions.First() };
            if (session.ToggleGroup().Length > 0) throw new InvalidOperationException("Could not select CAN peripherals.");
            if (session.Toggle(model.Options.First(option => option.Kind == PeripheralKind.Serial), true).Length > 0)
                throw new InvalidOperationException("Could not select a serial peripheral.");
            string workspace = ProjectGenerator.Create(model, session.Crystal, model.Id, args[1], session.Selected);
            string folder = Path.GetDirectoryName(workspace);
            string ioc = File.ReadAllText(Path.Combine(folder, model.Id + ".ioc"));
            if (!File.Exists(workspace) || !ioc.Contains("Mcu.CPN=" + model.Id) ||
                !File.ReadAllText(Path.Combine(folder, "Makefile")).Contains("Core/Src/can.c") ||
                !File.Exists(Path.Combine(folder, "PINOUT.md")) || !File.Exists(Path.Combine(folder, ".eide", "eide.yml")))
                throw new InvalidDataException("Generated project is incomplete: " + folder);
            if (model.IsF4 && (!ioc.Contains("CAN1.Prescaler=6") || !ioc.Contains("CAN1.BS1=CAN_BS1_5TQ")))
                throw new InvalidDataException("The F407 CAN1 preset does not match the shared default.");
        }
        Console.WriteLine("Generated projects for all STM32 models.");
        return 0;
    }
}
