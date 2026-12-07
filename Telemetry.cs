using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class Reading
{
    public double? Soc, Remaining, Rated, Grid, Battery, Backup, GridIn, GridOut, Load;
    public double? ReportedGrid, ReportedBattery, ReportedSolar, ReportedRemaining;
    public double? BatteryTemperature;
    public bool? ChargeAllowed, DischargeAllowed;
    public string Mode;
    public DateTime? ObservedAt;
    public StationModel Model;
    public bool Estimated, GridEstimated, FixedPort;
}

internal static class Telemetry
{
    private static int sequence;

    public static async Task<DiscoveredStation[]> Discover(int port)
    {
        var links = NetworkInterface.GetAllNetworkInterfaces()
            .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                              adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                              adapter.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
            .Where(link => link.Address.AddressFamily == AddressFamily.InterNetwork);
        var searches = new List<Task<List<DiscoveredStation>>>();
        foreach (var link in links)
        {
            var broadcast = BroadcastAddress(link.Address, link.IPv4Mask);
            if (broadcast != null)
                searches.Add(DiscoverLink(link.Address, new IPEndPoint(broadcast, port)));
        }
        return (await Task.WhenAll(searches).ConfigureAwait(false)).SelectMany(addresses => addresses)
            .GroupBy(station => station.Address).Select(group => group.First())
            .OrderBy(station => StationModels.Name(station.Model), StringComparer.Ordinal)
            .ThenBy(station => station.Address.ToString(), StringComparer.Ordinal).ToArray();
    }

    private static IPAddress BroadcastAddress(IPAddress address, IPAddress mask)
    {
        if (mask == null || mask.Equals(IPAddress.Any)) return null;
        byte[] network = address.GetAddressBytes(), subnet = mask.GetAddressBytes();
        // /31 and /32 links have no directed broadcast address.
        if ((subnet[3] & 2) != 0) return null;
        for (int i = 0; i < network.Length; i++) network[i] |= (byte)~subnet[i];
        return new IPAddress(network);
    }

    private static async Task<List<DiscoveredStation>> DiscoverLink(IPAddress local, IPEndPoint target)
    {
        var stations = new List<DiscoveredStation>();
        try
        {
            using (var udp = new UdpClient(new IPEndPoint(local, 0)) { EnableBroadcast = true })
            {
                var serializer = new JavaScriptSerializer();
                int id = Interlocked.Increment(ref sequence);
                var request = new { id, method = "Marstek.GetDevice", @params = new { ble_mac = "0" } };
                byte[] packet = Encoding.UTF8.GetBytes(serializer.Serialize(request));
                await udp.SendAsync(packet, packet.Length, target).ConfigureAwait(false);
                Task deadline = Task.Delay(1500);
                while (!deadline.IsCompleted)
                {
                    var receive = udp.ReceiveAsync();
                    if (await Task.WhenAny(receive, deadline).ConfigureAwait(false) != receive)
                    {
                        udp.Close();
                        try { await receive.ConfigureAwait(false); }
                        catch (SocketException) { }
                        catch (ObjectDisposedException) { }
                        break;
                    }
                    var response = await receive.ConfigureAwait(false);
                    if (response.RemoteEndPoint.Address.Equals(local)) continue;
                    try
                    {
                        var result = Result(serializer, response.Buffer, id, out var source);
                        object value;
                        var model = result != null && result.TryGetValue("device", out value)
                            ? StationModels.Parse(value as string) : StationModel.Auto;
                        if (model == StationModel.Auto && result != null) model = StationModels.Parse(source);
                        if (model != StationModel.Auto)
                            stations.Add(new DiscoveredStation(response.RemoteEndPoint.Address, model));
                    }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                }
            }
        }
        catch (SocketException) { } // Other interfaces can still reply.
        return stations;
    }

    private static async Task<(Dictionary<string, object> Data, string Source)> Query(
        IPEndPoint station, string method, bool fixedPort)
    {
        using (var udp = new UdpClient(new IPEndPoint(IPAddress.Any, fixedPort ? station.Port : 0)))
        {
            if (fixedPort) udp.EnableBroadcast = true;
            else udp.Connect(station);
            var serializer = new JavaScriptSerializer();
            int id = Interlocked.Increment(ref sequence);
            byte[] packet = Encoding.UTF8.GetBytes(serializer.Serialize(
                new { id, method, @params = new { id = 0 } }));
            if (fixedPort) await udp.SendAsync(packet, packet.Length, station).ConfigureAwait(false);
            else await udp.SendAsync(packet, packet.Length).ConfigureAwait(false);
            var deadline = Task.Delay(1200);
            while (!deadline.IsCompleted)
            {
                var receive = udp.ReceiveAsync();
                if (await Task.WhenAny(receive, deadline).ConfigureAwait(false) != receive) break;
                var reply = await receive.ConfigureAwait(false);
                if (!reply.RemoteEndPoint.Address.Equals(station.Address)) continue;
                var result = Result(serializer, reply.Buffer, id, out var source);
                if (result != null) return (result, source);
                if (!fixedPort) throw new FormatException("The station returned an invalid response for " + method);
            }
            throw new TimeoutException();
        }
    }

    private static Dictionary<string, object> Result(JavaScriptSerializer serializer, byte[] packet, int id, out string source)
    {
        var reply = serializer.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(packet));
        source = reply != null && reply.TryGetValue("src", out var name) ? name as string : null;
        object result;
        return Number(reply, "id") == id && reply.TryGetValue("result", out result)
            ? result as Dictionary<string, object> : null;
    }

    private static double? Number(Dictionary<string, object> values, string key)
    {
        object raw;
        double number;
        if (values == null || !values.TryGetValue(key, out raw) || raw == null || raw is bool ||
            !double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out number) ||
            double.IsNaN(number) || double.IsInfinity(number))
            return null;
        return number;
    }

    private static bool? Permission(Dictionary<string, object> values, string key)
    {
        if (values == null || !values.TryGetValue(key, out object raw)) return null;
        return raw is bool flag ? flag : (bool?)null;
    }

    public static async Task<Reading> Read(IPEndPoint station, int batterySign, int gridSign,
        StationModel selectedModel, bool? lastFixedPort, bool venusAUpsBypass)
    {
        bool fixedPort = lastFixedPort ?? (selectedModel == StationModel.VenusEMini);
        (Dictionary<string, object> Data, string Source) first;
        try { first = await Query(station, "ES.GetStatus", fixedPort).ConfigureAwait(false); }
        catch (Exception error) when (!lastFixedPort.HasValue &&
            (selectedModel == StationModel.Auto || selectedModel == StationModel.VenusEMini) &&
            (error is TimeoutException || error is SocketException))
        {
            fixedPort = !fixedPort;
            first = await Query(station, "ES.GetStatus", fixedPort).ConfigureAwait(false);
        }
        var energy = first.Data;
        var model = selectedModel == StationModel.Auto ? StationModels.Parse(first.Source) : selectedModel;
        DateTime observedAt = DateTime.Now;
        Dictionary<string, object> battery = null;
        if (!StationModels.SlowPolling(model))
        {
            try { battery = (await Query(station, "Bat.GetStatus", fixedPort).ConfigureAwait(false)).Data; }
            catch (Exception error) when (error is TimeoutException || error is SocketException ||
                                          error is FormatException || error is ArgumentException || error is InvalidOperationException) { }
        }

        var reading = new Reading {
            ObservedAt = observedAt,
            BatteryTemperature = Number(battery, "bat_temp"),
            ChargeAllowed = Permission(battery, "charg_flag"),
            DischargeAllowed = Permission(battery, "dischrg_flag"),
            Model = model,
            FixedPort = fixedPort,
            Soc = Number(energy, "bat_soc") ?? Number(battery, "soc"),
            Rated = Number(battery, "rated_capacity") ?? Number(energy, "bat_cap"),
            ReportedRemaining = Number(battery, "bat_capacity"),
            ReportedGrid = Number(energy, "ongrid_power"),
            ReportedBattery = Number(energy, "bat_power"),
            ReportedSolar = Number(energy, "pv_power"),
            Backup = Number(energy, "offgrid_power"),
            GridIn = Number(energy, "total_grid_input_energy"),
            GridOut = Number(energy, "total_grid_output_energy"),
            Load = Number(energy, "total_load_energy")
        };
        reading.Remaining = reading.ReportedRemaining ?? reading.Rated * reading.Soc / 100;
        reading.Grid = reading.ReportedGrid * gridSign;
        reading.Battery = reading.ReportedBattery * batterySign;
        if (model == StationModel.VenusA)
        {
            try
            {
                var mode = (await Query(station, "ES.GetMode", fixedPort).ConfigureAwait(false)).Data;
                object value;
                if (mode.TryGetValue("mode", out value) && value != null)
                    reading.Mode = Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            }
            catch (Exception error) when (error is TimeoutException || error is SocketException ||
                                          error is FormatException || error is ArgumentException || error is InvalidOperationException) { }
        }
        // In this UPS charging case, the grid field represents the charger draw.
        // Add the bypass load to show the estimated total input at the wall.
        // Venus A can report Manual or omit the operating mode during UPS bypass.
        bool bypassMode = venusAUpsBypass || string.IsNullOrWhiteSpace(reading.Mode) ||
            string.Equals(reading.Mode, "Manual", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(reading.Mode, "UPS", StringComparison.OrdinalIgnoreCase) || reading.Mode == "4";
        if (model == StationModel.VenusA && bypassMode && !reading.Battery.HasValue &&
            reading.Grid < 0 && reading.Backup > 0 && reading.ReportedSolar == 0)
        {
            reading.Grid -= reading.Backup;
            reading.GridEstimated = true;
        }
        // Full Venus A in UPS bypass can report zero charger draw while supplying the outlet.
        // This is an estimate until a direct battery reading or a lower SOC is reported.
        if (model == StationModel.VenusA && bypassMode && reading.Soc == 100 &&
            !reading.Battery.HasValue && reading.Grid == 0 && reading.Backup > 0 && reading.ReportedSolar == 0)
        {
            reading.Grid = -reading.Backup;
            reading.GridEstimated = true;
        }
        if (!reading.Battery.HasValue)
        {
            // AC-only models may omit fields for inputs or outputs they do not have.
            double? solar = reading.ReportedSolar;
            double? backup = reading.Backup;
            if (model == StationModel.VenusC || model == StationModel.VenusE || model == StationModel.VenusE2 ||
                model == StationModel.VenusE3 || model == StationModel.VenusEMini)
            {
                solar = solar ?? 0;
                backup = backup ?? 0;
            }
            reading.Battery = solar - reading.Grid - backup;
            reading.Estimated = reading.Battery.HasValue;
        }
        return reading;
    }

    public static double? Minutes(Reading reading, double discharge, int reserve)
    {
        if (discharge <= 0 || !reading.Remaining.HasValue || reading.Remaining < 0 ||
            (reserve > 0 && (!reading.Rated.HasValue || reading.Rated <= 0)))
            return null;
        return Math.Max(0, (reading.Remaining.Value - (reading.Rated ?? 0) * reserve / 100) * 60 / discharge);
    }
}
