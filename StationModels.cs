using System;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

internal enum StationModel
{
    Auto, VenusA, VenusC, VenusD, VenusE, VenusE2, VenusE3, VenusEMini,
    VenusE4, VenusEMax, VenusEPro, VenusG, VenusX
}

internal static class StationModels
{
    public static StationModel Parse(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier)) return StationModel.Auto;
        string name = Regex.Replace(identifier.Trim(), @"[-_:][0-9a-f]{12}$", "", RegexOptions.IgnoreCase);
        name = new string(name.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        switch (name)
        {
            case "VENUSA": case "VNSA": case "VNSA0": return StationModel.VenusA;
            case "VENUSC": case "VNSC": case "VNSC0": return StationModel.VenusC;
            case "VENUSD": case "VNSD": case "VNSD0": return StationModel.VenusD;
            case "VENUSE": case "VNSE": case "VNSE0": case "HMG50": return StationModel.VenusE;
            case "VENUSE2": case "VENUSE20": return StationModel.VenusE2;
            case "VENUSE3": case "VENUSE30": case "VNSE3": case "VNSE30": return StationModel.VenusE3;
            case "VENUSEMINI": case "VNSEM": case "VNSEM0": case "VNSEMINI0": return StationModel.VenusEMini;
            case "VENUSE4": case "VENUSE40": return StationModel.VenusE4;
            case "VENUSEMAX": return StationModel.VenusEMax;
            case "VENUSEPRO": return StationModel.VenusEPro;
            case "VENUSG": return StationModel.VenusG;
            case "VENUSX": return StationModel.VenusX;
            default: return StationModel.Auto;
        }
    }

    public static string Name(StationModel model)
    {
        switch (model)
        {
            case StationModel.VenusA: return "Venus A";
            case StationModel.VenusC: return "Venus C";
            case StationModel.VenusD: return "Venus D";
            case StationModel.VenusE: return "Venus E";
            case StationModel.VenusE2: return "Venus E 2.0";
            case StationModel.VenusE3: return "Venus E 3.0";
            case StationModel.VenusEMini: return "Venus E Mini";
            case StationModel.VenusE4: return "Venus E 4.0";
            case StationModel.VenusEMax: return "Venus E Max";
            case StationModel.VenusEPro: return "Venus E Pro";
            case StationModel.VenusG: return "Venus G";
            case StationModel.VenusX: return "Venus X";
            default: return "Marstek";
        }
    }

    public static bool Experimental(StationModel model)
    {
        return model == StationModel.VenusE2 || model >= StationModel.VenusE4;
    }

    public static bool SlowPolling(StationModel model)
    {
        return model == StationModel.VenusC || model == StationModel.VenusE2;
    }
}

internal sealed class DiscoveredStation
{
    public readonly IPAddress Address;
    public readonly StationModel Model;

    public DiscoveredStation(IPAddress address, StationModel model)
    {
        Address = address;
        Model = model;
    }

    public override string ToString() { return StationModels.Name(Model) + " · " + Address; }
}
