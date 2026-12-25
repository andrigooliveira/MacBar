using System.Runtime.InteropServices;

namespace MacBar;

public static partial class AudioVolume
{
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }

    /// <summary>A forca do som de um programa, de 0 a 1. So le o medidor do Windows: nao grava nem escuta nada.</summary>
    public sealed class Meter : IDisposable
    {
        readonly List<object> _sessions = [];
        double _top = 0.02, _low;

        /// <summary>key: a chave do programa na dock. Navegadores e apps da Loja podem ter varias sessoes.</summary>
        public Meter(string key)
        {
            var app = Facts.Of(key);
            var package = app.Exe == "" ? @"\WindowsApps\" + app.Id + "_" : null;
            EachSession((_, exe, _, session) =>
            {
                var same = package is null ? DockItem.NormalizePath(exe).Equals(app.Exe, StringComparison.OrdinalIgnoreCase) : exe.Contains(package, StringComparison.OrdinalIgnoreCase);
                if (same && session is IAudioMeterInformation) _sessions.Add(session); else Free(session);
            });
        }

        public bool Found => _sessions.Count > 0;

        /// <summary>Entre o mais baixo e o mais alto dos ultimos segundos: musica baixinha ou sempre forte tambem mexe.</summary>
        public double Read()
        {
            float peak = 0;
            foreach (var s in _sessions)
                if (((IAudioMeterInformation)s).GetPeakValue(out var p) == 0) peak = Math.Max(peak, p);
            _top = Math.Max(Math.Max(peak, _top * 0.995), 0.02);
            _low = Math.Min(peak, _low + (peak - _low) * 0.03);
            return Math.Clamp((peak - _low) / Math.Max(_top - _low, _top * 0.15), 0, 1);
        }

        public void Dispose()
        {
            foreach (var s in _sessions) Free(s);
            _sessions.Clear();
        }
    }
}
