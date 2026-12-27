using ObdFaultCode.Api.Models;

namespace ObdFaultCode.Api.Services;

/// <summary>
/// In-memory catalogue of generic (SAE-standardised) OBD-II fault codes with
/// plain-language explanations. Manufacturer-specific codes (P1xxx and
/// friends) are deliberately out of scope: their meaning varies by make, so
/// guessing at them would mislead drivers.
///
/// The lookup normalises user input — "p0300", " P0300 " and "P0300" all
/// resolve to the same entry — because codes arrive from scanners, photos
/// and handwriting, not from careful typists.
/// </summary>
public sealed class FaultCodeCatalogue
{
    private readonly IReadOnlyList<FaultCode> _codes;
    private readonly IReadOnlyDictionary<string, FaultCode> _byCode;

    public FaultCodeCatalogue()
    {
        _codes = Seed();
        _byCode = _codes.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<FaultCode> All => _codes;

    public IReadOnlyList<string> Systems =>
        _codes.Select(c => c.System).Distinct().OrderBy(s => s).ToList();

    /// <summary>Returns the entry for <paramref name="rawCode"/>, or null.</summary>
    public FaultCode? Find(string? rawCode)
    {
        var normalised = Normalise(rawCode);
        return normalised is not null && _byCode.TryGetValue(normalised, out var entry)
            ? entry
            : null;
    }

    /// <summary>
    /// Filters the catalogue. Every supplied filter must match; a null or
    /// blank filter matches everything.
    /// </summary>
    public IReadOnlyList<FaultCode> Search(string? system, Severity? severity, string? text)
    {
        IEnumerable<FaultCode> query = _codes;

        if (!string.IsNullOrWhiteSpace(system))
        {
            query = query.Where(c =>
                string.Equals(c.System, system.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        if (severity is not null)
        {
            query = query.Where(c => c.Severity == severity);
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            var needle = text.Trim();
            query = query.Where(c =>
                c.Code.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || c.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || c.PlainExplanation.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        return query.OrderBy(c => c.Code).ToList();
    }

    /// <summary>
    /// Canonical form of a DTC: trimmed, upper-case, exactly one system
    /// letter (P/B/C/U) plus four digits. Returns null for anything else,
    /// so malformed input is a clean "not found" instead of a crash.
    /// </summary>
    public static string? Normalise(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return null;
        }

        var code = rawCode.Trim().ToUpperInvariant();
        if (code.Length != 5 || !"PBCU".Contains(code[0]))
        {
            return null;
        }

        return code.Skip(1).All(char.IsDigit) ? code : null;
    }

    private static IReadOnlyList<FaultCode> Seed() =>
    [
        new("P0101", "Powertrain", "Mass air flow sensor range/performance",
            "The engine computer is getting air-flow readings that do not match what it expects for the current speed and load.",
            Severity.Medium,
            ["Dirty or failing mass air flow sensor", "Air leak after the sensor", "Clogged air filter"],
            "Usually safe to drive gently to a garage; expect rough idling or higher fuel use."),
        new("P0113", "Powertrain", "Intake air temperature sensor high input",
            "The sensor that measures incoming air temperature is reporting an implausibly cold reading, which skews the fuel mixture.",
            Severity.Low,
            ["Disconnected or damaged sensor", "Wiring fault", "Sensor failure"],
            "Safe to drive; book a check soon, as fuel economy and emissions suffer."),
        new("P0128", "Powertrain", "Coolant temperature below thermostat regulating temperature",
            "The engine is warming up too slowly or running cooler than it should, most often because the thermostat is stuck open.",
            Severity.Medium,
            ["Thermostat stuck open", "Low coolant level", "Faulty coolant temperature sensor"],
            "Safe for short trips; fix soon to avoid extra fuel use and cabin heating problems."),
        new("P0131", "Powertrain", "Oxygen sensor low voltage (bank 1, sensor 1)",
            "The upstream oxygen sensor is reporting a lean exhaust mixture or is no longer responding properly.",
            Severity.Medium,
            ["Ageing oxygen sensor", "Exhaust leak before the sensor", "Fuel delivery problem"],
            "Safe to drive to a garage; a lean mixture can damage the catalytic converter over time."),
        new("P0171", "Powertrain", "System too lean (bank 1)",
            "The engine is getting too much air or too little fuel on bank 1, so the computer has reached the limit of its correction.",
            Severity.Medium,
            ["Vacuum or intake air leak", "Weak fuel pump or clogged filter", "Dirty mass air flow sensor"],
            "Drive gently and get it checked promptly; prolonged lean running can harm the engine."),
        new("P0172", "Powertrain", "System too rich (bank 1)",
            "The engine is getting too much fuel or too little air on bank 1.",
            Severity.Medium,
            ["Leaking fuel injector", "Faulty fuel pressure regulator", "Dirty air filter or mass air flow sensor"],
            "Safe for a short drive to a garage; watch for fuel smell or black exhaust smoke."),
        new("P0300", "Powertrain", "Random/multiple cylinder misfire detected",
            "One or more cylinders are misfiring at random rather than one cylinder consistently, so combustion is uneven.",
            Severity.High,
            ["Worn spark plugs or ignition coils", "Fuel delivery problem", "Vacuum leak or low compression"],
            "Avoid high load and long drives; a flashing check-engine light means slow down and stop safely."),
        new("P0301", "Powertrain", "Cylinder 1 misfire detected",
            "Cylinder 1 is not firing properly, so the engine runs unevenly and loses power.",
            Severity.High,
            ["Faulty spark plug or ignition coil on cylinder 1", "Clogged injector", "Low compression"],
            "Drive gently and briefly only; unburnt fuel can overheat the catalytic converter."),
        new("P0325", "Powertrain", "Knock sensor circuit malfunction",
            "The sensor that listens for engine knock is not reporting, so the computer cannot protect the engine by retarding timing.",
            Severity.Medium,
            ["Failed knock sensor", "Damaged wiring or connector"],
            "Avoid hard acceleration until repaired; normal gentle driving is usually fine."),
        new("P0335", "Powertrain", "Crankshaft position sensor circuit malfunction",
            "The computer is not receiving a reliable crankshaft position signal, which it needs to time fuel and spark.",
            Severity.Critical,
            ["Failed crankshaft position sensor", "Damaged wiring", "Reluctor ring problem"],
            "The engine may stall or refuse to start; do not rely on the car until this is fixed."),
        new("P0340", "Powertrain", "Camshaft position sensor circuit malfunction",
            "The camshaft position signal is missing or implausible, so valve timing and injection sequencing are degraded.",
            Severity.High,
            ["Failed camshaft position sensor", "Timing belt/chain problem", "Wiring fault"],
            "Get it checked promptly; hard starting and stalling are common with this code."),
        new("P0401", "Powertrain", "Exhaust gas recirculation flow insufficient",
            "Less exhaust gas is being recirculated than the computer commanded, which raises combustion temperatures and emissions.",
            Severity.Low,
            ["Carbon-clogged EGR passages", "Stuck EGR valve", "Faulty EGR position sensor"],
            "Safe to drive; schedule a repair, as emissions will fail inspection in many places."),
        new("P0420", "Powertrain", "Catalyst system efficiency below threshold (bank 1)",
            "The catalytic converter on bank 1 is no longer cleaning the exhaust as effectively as it should.",
            Severity.Medium,
            ["Ageing catalytic converter", "Exhaust leak", "Faulty downstream oxygen sensor", "Long-running misfire or rich mixture"],
            "Safe to drive short-term; fix the root cause first, or a new converter will fail the same way."),
        new("P0442", "Powertrain", "Evaporative emission system leak detected (small leak)",
            "A small leak was detected in the fuel vapour recovery system that keeps petrol fumes out of the air.",
            Severity.Low,
            ["Loose or damaged fuel cap", "Cracked vapour hose", "Faulty purge or vent valve"],
            "Check the fuel cap first — tighten it and see if the light clears after a few trips."),
        new("P0455", "Powertrain", "Evaporative emission system leak detected (large leak)",
            "A large leak was detected in the fuel vapour recovery system.",
            Severity.Medium,
            ["Missing or badly seated fuel cap", "Disconnected vapour hose", "Failed vent valve"],
            "Check the fuel cap; if you smell fuel strongly, do not drive and get help."),
        new("P0507", "Powertrain", "Idle air control system RPM higher than expected",
            "The engine idles faster than commanded, suggesting extra air is entering or the idle control is stuck.",
            Severity.Low,
            ["Vacuum leak", "Dirty or stuck throttle body", "Faulty idle air control valve"],
            "Safe to drive; a high idle wastes fuel and makes low-speed control jerky."),
        new("P0562", "Powertrain", "System voltage low",
            "The charging system voltage dropped below the expected range, so electrical systems may behave unpredictably.",
            Severity.High,
            ["Failing alternator", "Weak or dead battery", "Corroded battery terminals or grounds"],
            "The car may stall once the battery drains; drive directly to a garage or call for help."),
        new("P0606", "Powertrain", "Engine control module processor fault",
            "The engine computer detected an internal fault in its own processing, which can cause unpredictable behaviour.",
            Severity.Critical,
            ["Internal ECU failure", "Low or unstable supply voltage", "Software fault"],
            "Do not rely on the car; have it towed or checked before driving further."),
        new("P0700", "Powertrain", "Transmission control system malfunction",
            "The transmission computer has stored a fault of its own and is asking the engine computer to turn on the warning light.",
            Severity.High,
            ["A transmission-specific fault code is stored alongside", "Low transmission fluid", "Solenoid or sensor failure"],
            "Read the transmission codes for the real cause; avoid long or loaded drives until then."),
        new("P0715", "Powertrain", "Input/turbine speed sensor circuit malfunction",
            "The transmission input speed signal is missing or implausible, so shift timing cannot be calculated properly.",
            Severity.High,
            ["Failed input speed sensor", "Damaged wiring", "Internal transmission problem"],
            "Expect harsh or delayed shifts; drive gently to a garage."),
        new("B0028", "Body", "Right side airbag deployment control fault",
            "A fault was detected in the deployment circuit for the right side airbag, so it may not deploy in a crash.",
            Severity.Critical,
            ["Damaged wiring or connector under the seat", "Faulty airbag module", "Previous crash repair issue"],
            "Airbag faults are safety-critical; have a qualified technician inspect it before carrying passengers."),
        new("B1000", "Body", "Electronic control unit fault (body)",
            "A body control module reported an internal fault, which can affect lights, locks and other body electronics.",
            Severity.Medium,
            ["Internal module failure", "Low supply voltage", "Water ingress"],
            "Check that lights and locks work before driving; book a diagnostic session."),
        new("C0035", "Chassis", "Left front wheel speed sensor circuit fault",
            "The ABS computer is not getting a reliable speed signal from the left front wheel, so ABS and stability control may be disabled.",
            Severity.High,
            ["Damaged wheel speed sensor or tone ring", "Wiring damage near the wheel", "Wheel bearing play"],
            "Normal braking still works, but ABS may not; drive cautiously, especially in the wet."),
        new("C0265", "Chassis", "ABS motor relay circuit fault",
            "The relay that powers the ABS pump motor is not operating as commanded, so anti-lock braking may be unavailable.",
            Severity.High,
            ["Failed ABS relay", "Blown fuse or corroded connection", "Faulty ABS module"],
            "Drive cautiously and have the braking system inspected promptly."),
        new("U0100", "Network", "Lost communication with engine control module",
            "Other modules have stopped hearing from the engine computer on the vehicle network, which usually points to power, ground or bus wiring.",
            Severity.Critical,
            ["ECU power or ground fault", "CAN bus wiring damage", "Failed ECU"],
            "The car may not start or may stall; this needs professional diagnosis."),
        new("U0121", "Network", "Lost communication with anti-lock brake system module",
            "The ABS module has stopped communicating on the vehicle network, so ABS and stability functions are likely offline.",
            Severity.High,
            ["ABS module power or ground fault", "CAN bus wiring damage", "Failed ABS module"],
            "Brakes still work without ABS; drive cautiously and get it inspected."),
    ];
}
