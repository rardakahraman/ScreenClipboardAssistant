using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ScreenClipboardAssistant.Interop;

public enum AudioRecorderErrorKind
{
    None = 0,
    NoDevice = 1,
    DeviceBusy = 2,
    AccessDeniedOrFailed = 3
}

public sealed record AudioInputDeviceInfo(int DeviceIndex, string Name);

public sealed record AudioCaptureResult(
    bool Success,
    byte[]? WavBytes,
    int DurationMs,
    double RmsLevel,
    AudioRecorderErrorKind ErrorKind = AudioRecorderErrorKind.None,
    string? ErrorDetail = null);

/// <summary>
/// Zero-NuGet Windows winmm.dll in-memory 16 kHz, 16-bit mono PCM WAV recorder.
/// Uses CALLBACK_EVENT (never calls waveIn* inside a WinMM callback) so there is
/// zero deadlock risk and zero GC callback delegate hazard. Never writes to disk.
/// </summary>
public sealed class AudioRecorderInterop : IDisposable
{
    public const int SampleRate = 16000;
    public const short BitsPerSample = 16;
    public const short Channels = 1;

    private const int BufferCount = 4;
    private const int BufferDurationMs = 100;
    private const int BytesPerSample = BitsPerSample / 8;
    private const int BytesPerSecond = SampleRate * Channels * BytesPerSample;
    private const int BufferBytes = (BytesPerSecond * BufferDurationMs) / 1000; // 3200 bytes

    private const uint WaveMapper = 0xFFFFFFFF;
    private const uint CallbackEvent = 0x00050000;
    private const uint WhdrDone = 0x00000001;
    private const uint WhdrPrepared = 0x00000002;

    private const int MmSysErrNoError = 0;
    private const int MmSysErrBadDeviceId = 2;
    private const int MmSysErrAllocated = 4;
    private const int MmSysErrNoDriver = 6;

    public const int EnvelopeBinCount = 10;
    public const int WaveformBarCount = 7;

    private readonly object _sync = new();
    private readonly float[] _envelopeBins = new float[EnvelopeBinCount];
    private readonly float[] _waveformBars = new float[WaveformBarCount];
    private float _currentRms;
    private float _rawRms;
    private IntPtr _hWaveIn = IntPtr.Zero;
    private AutoResetEvent? _waveEvent;
    private Task? _workerTask;
    private MemoryStream? _pcmStream;
    private byte[][]? _buffers;
    private GCHandle[]? _bufferHandles;
    private GCHandle[]? _headerHandles;
    private IntPtr[]? _headerPtrs;
    private volatile bool _recording;
    private volatile bool _stopping;
    private bool _disposed;

    public bool IsRecording => _recording;

    public void CopyWaveformBarsSnapshot(Span<float> dest, out float rms)
    {
        lock (_sync)
        {
            if (!_recording)
            {
                dest.Clear();
                rms = 0f;
                return;
            }

            var count = Math.Min(dest.Length, _waveformBars.Length);
            for (var i = 0; i < count; i++)
                dest[i] = _waveformBars[i];
            for (var i = count; i < dest.Length; i++)
                dest[i] = 0f;
            rms = _rawRms;
        }
    }

    public void CopyEnvelopeSnapshot(Span<float> destination, out float rms)
    {
        lock (_sync)
        {
            if (!_recording)
            {
                destination.Clear();
                rms = 0f;
                return;
            }

            var count = Math.Min(destination.Length, _envelopeBins.Length);
            for (var i = 0; i < count; i++)
                destination[i] = _envelopeBins[i];
            for (var i = count; i < destination.Length; i++)
                destination[i] = 0f;
            rms = _currentRms;
        }
    }

    public static bool HasCaptureDevice()
    {
        try
        {
            return waveInGetNumDevs() > 0;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AudioRecorderInterop.HasCaptureDevice] {ex.Message}");
            return false;
        }
    }

    public static IReadOnlyList<AudioInputDeviceInfo> GetInputDevices()
    {
        var list = new List<AudioInputDeviceInfo>();
        try
        {
            var count = waveInGetNumDevs();
            var capsSize = Marshal.SizeOf<WaveInCapsW>();
            for (uint i = 0; i < count; i++)
            {
                if (waveInGetDevCapsW(i, out var caps, (uint)capsSize) == MmSysErrNoError)
                {
                    var name = (caps.szPname ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(name))
                        name = $"Microphone {i + 1}";
                    list.Add(new AudioInputDeviceInfo((int)i, name));
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[AudioRecorderInterop.GetInputDevices] {ex.Message}");
        }
        return list;
    }

    public static float ComputeSpeechThresholdFromSensitivity(int micSensitivity, float noiseFloorRms)
    {
        var sens = Math.Clamp(micSensitivity, 10, 100);
        var t = (sens - 10f) / 90f; // 0.0 = most sensitive (quiet mic), 1.0 = strongest noise filter
        var baseFloor = 0.0035f + t * 0.022f;
        var mult = 1.55f + t * 2.15f;
        return Math.Clamp(Math.Max(baseFloor, noiseFloorRms * mult), 0.0035f, 0.095f);
    }

    public (bool Started, AudioRecorderErrorKind ErrorKind, string? ErrorDetail) StartRecording(int deviceIndex = -1)
    {
        lock (_sync)
        {
            if (_disposed)
                return (false, AudioRecorderErrorKind.AccessDeniedOrFailed, "Recorder disposed.");

            if (_recording)
                return (true, AudioRecorderErrorKind.None, null);

            var devCount = waveInGetNumDevs();
            if (devCount == 0)
                return (false, AudioRecorderErrorKind.NoDevice, "No microphone device detected.");

            try
            {
                _waveEvent = new AutoResetEvent(false);
                _pcmStream = new MemoryStream(capacity: BytesPerSecond * 8);

                var format = new WaveFormatEx
                {
                    wFormatTag = 1, // WAVE_FORMAT_PCM
                    nChannels = Channels,
                    nSamplesPerSec = SampleRate,
                    wBitsPerSample = BitsPerSample,
                    nBlockAlign = (short)(Channels * BytesPerSample),
                    nAvgBytesPerSec = BytesPerSecond,
                    cbSize = 0
                };

                var requestedDevice = (deviceIndex >= 0 && deviceIndex < devCount)
                    ? (uint)deviceIndex
                    : WaveMapper;

                var openResult = waveInOpen(
                    out _hWaveIn,
                    requestedDevice,
                    ref format,
                    _waveEvent.SafeWaitHandle.DangerousGetHandle(),
                    IntPtr.Zero,
                    CallbackEvent);

                // Automatic fallback to WAVE_MAPPER if a previously selected device was unplugged/unavailable
                if ((openResult != MmSysErrNoError || _hWaveIn == IntPtr.Zero) && requestedDevice != WaveMapper)
                {
                    _hWaveIn = IntPtr.Zero;
                    openResult = waveInOpen(
                        out _hWaveIn,
                        WaveMapper,
                        ref format,
                        _waveEvent.SafeWaitHandle.DangerousGetHandle(),
                        IntPtr.Zero,
                        CallbackEvent);
                }

                if (openResult != MmSysErrNoError || _hWaveIn == IntPtr.Zero)
                {
                    var kind = MapOpenError(openResult);
                    CleanupResourcesLocked();
                    return (false, kind, $"waveInOpen failed (MMRESULT={openResult}).");
                }

                _buffers = new byte[BufferCount][];
                _bufferHandles = new GCHandle[BufferCount];
                _headerHandles = new GCHandle[BufferCount];
                _headerPtrs = new IntPtr[BufferCount];

                var headerSize = Marshal.SizeOf<WaveHdr>();
                for (var i = 0; i < BufferCount; i++)
                {
                    _buffers[i] = new byte[BufferBytes];
                    _bufferHandles[i] = GCHandle.Alloc(_buffers[i], GCHandleType.Pinned);

                    var hdr = new WaveHdr
                    {
                        lpData = _bufferHandles[i].AddrOfPinnedObject(),
                        dwBufferLength = (uint)BufferBytes,
                        dwBytesRecorded = 0,
                        dwUser = IntPtr.Zero,
                        dwFlags = 0,
                        dwLoops = 0,
                        lpNext = IntPtr.Zero,
                        reserved = IntPtr.Zero
                    };

                    _headerHandles[i] = GCHandle.Alloc(hdr, GCHandleType.Pinned);
                    _headerPtrs[i] = _headerHandles[i].AddrOfPinnedObject();

                    var prepRes = waveInPrepareHeader(_hWaveIn, _headerPtrs[i], headerSize);
                    if (prepRes != MmSysErrNoError)
                    {
                        CleanupResourcesLocked();
                        return (false, AudioRecorderErrorKind.AccessDeniedOrFailed, $"waveInPrepareHeader failed (MMRESULT={prepRes}).");
                    }

                    var addRes = waveInAddBuffer(_hWaveIn, _headerPtrs[i], headerSize);
                    if (addRes != MmSysErrNoError)
                    {
                        CleanupResourcesLocked();
                        return (false, AudioRecorderErrorKind.AccessDeniedOrFailed, $"waveInAddBuffer failed (MMRESULT={addRes}).");
                    }
                }

                var startRes = waveInStart(_hWaveIn);
                if (startRes != MmSysErrNoError)
                {
                    _stopping = true;
                    _recording = false;
                    CleanupResourcesLocked();
                    return (false, MapOpenError(startRes), $"waveInStart failed (MMRESULT={startRes}).");
                }

                _stopping = false;
                _recording = true;
                _workerTask = Task.Run(CaptureLoop);

                return (true, AudioRecorderErrorKind.None, null);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AudioRecorderInterop.StartRecording] {ex.Message}");
                CleanupResourcesLocked();
                return (false, AudioRecorderErrorKind.AccessDeniedOrFailed, ex.Message);
            }
        }
    }

    public AudioCaptureResult StopRecording(bool discardAudio = false)
    {
        Task? workerToWait;
        IntPtr handleToReset;

        lock (_sync)
        {
            if (!_recording && _hWaveIn == IntPtr.Zero)
                return new AudioCaptureResult(false, null, 0, 0.0);

            _stopping = true;
            _recording = false;
            handleToReset = _hWaveIn;
            workerToWait = _workerTask;
        }

        // Stop & reset outside _sync so the worker loop can drain any final WHDR_DONE buffer without deadlocking
        if (handleToReset != IntPtr.Zero)
        {
            try
            {
                _ = waveInStop(handleToReset);
                _ = waveInReset(handleToReset);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AudioRecorderInterop.StopRecording] Reset error: {ex.Message}");
            }
        }

        try { _waveEvent?.Set(); }
        catch (ObjectDisposedException) { /* already closed */ }

        if (workerToWait is not null)
        {
            try { workerToWait.Wait(TimeSpan.FromMilliseconds(500)); }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AudioRecorderInterop.StopRecording] Worker wait: {ex.Message}");
            }
        }

        lock (_sync)
        {
            byte[]? pcmBytes = null;
            if (!discardAudio && _pcmStream is not null)
            {
                DrainCompletedBuffersLocked(requeue: false);
                if (_pcmStream.Length > 0)
                    pcmBytes = _pcmStream.ToArray();
            }

            CleanupResourcesLocked();

            if (discardAudio || pcmBytes is null || pcmBytes.Length == 0)
                return new AudioCaptureResult(true, null, 0, 0.0);

            var durationMs = (int)Math.Round(pcmBytes.Length * 1000.0 / BytesPerSecond);
            var rms = ComputeNormalizedRms16Bit(pcmBytes);
            var wavBytes = BuildWavInMemory(pcmBytes);
            return new AudioCaptureResult(true, wavBytes, durationMs, rms);
        }
    }

    private void CaptureLoop()
    {
        while (!_stopping)
        {
            try
            {
                var ev = _waveEvent;
                if (ev is null)
                    break;

                ev.WaitOne(120);
                if (_stopping)
                    break;

                lock (_sync)
                {
                    if (_stopping || _hWaveIn == IntPtr.Zero)
                        break;

                    DrainCompletedBuffersLocked(requeue: true);
                }
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AudioRecorderInterop.CaptureLoop] {ex.Message}");
                break;
            }
        }
    }

    private void DrainCompletedBuffersLocked(bool requeue)
    {
        if (_headerPtrs is null || _buffers is null || _pcmStream is null || _hWaveIn == IntPtr.Zero)
            return;

        var headerSize = Marshal.SizeOf<WaveHdr>();
        for (var i = 0; i < _headerPtrs.Length; i++)
        {
            var ptr = _headerPtrs[i];
            if (ptr == IntPtr.Zero)
                continue;

            var hdr = Marshal.PtrToStructure<WaveHdr>(ptr);
            if ((hdr.dwFlags & WhdrDone) == 0)
                continue;

            var recorded = (int)Math.Min(hdr.dwBytesRecorded, (uint)_buffers[i].Length);
            if (recorded > 0)
            {
                _pcmStream.Write(_buffers[i], 0, recorded);
                UpdateEnvelopeLocked(_buffers[i], recorded);
            }

            // Clear WHDR_DONE and dwBytesRecorded before re-queueing (or to avoid double-read on final drain)
            hdr.dwBytesRecorded = 0;
            hdr.dwFlags &= ~WhdrDone;
            Marshal.StructureToPtr(hdr, ptr, fDeleteOld: false);

            if (requeue && !_stopping)
                _ = waveInAddBuffer(_hWaveIn, ptr, headerSize);
        }
    }

    private void UpdateEnvelopeLocked(byte[] pcmBuffer, int byteCount)
    {
        var totalSamples = byteCount / 2;
        if (totalSamples < EnvelopeBinCount)
            return;

        var samplesPerBin = totalSamples / EnvelopeBinCount;
        double totalSumSq = 0.0;

        for (var b = 0; b < EnvelopeBinCount; b++)
        {
            var startSample = b * samplesPerBin;
            var endSample = (b == EnvelopeBinCount - 1) ? totalSamples : startSample + samplesPerBin;
            double binSumSq = 0.0;
            var count = endSample - startSample;

            for (var s = startSample; s < endSample; s++)
            {
                var idx = s * 2;
                short sample = (short)(pcmBuffer[idx] | (pcmBuffer[idx + 1] << 8));
                var norm = sample / 32768.0;
                binSumSq += norm * norm;
            }

            totalSumSq += binSumSq;
            var binRms = count > 0 ? MathF.Sqrt((float)(binSumSq / count)) : 0f;
            // Boost speech range (0.01..0.20) smoothly into 0..1 visual amplitude
            var visual = Math.Clamp(binRms * 5.5f, 0f, 1f);
            _envelopeBins[b] = _envelopeBins[b] * 0.52f + visual * 0.48f;
        }

        var overallRms = MathF.Sqrt((float)(totalSumSq / totalSamples));
        _rawRms = overallRms;
        var visualRms = Math.Clamp(overallRms * 5.5f, 0f, 1f);
        _currentRms = _currentRms * 0.50f + visualRms * 0.50f;

        // 7-bar high-pass-weighted energy bands (zero allocation, no FFT)
        var samplesPerBar = totalSamples / WaveformBarCount;
        if (samplesPerBar >= 2)
        {
            for (var bar = 0; bar < WaveformBarCount; bar++)
            {
                var startS = bar * samplesPerBar;
                var endS = (bar == WaveformBarCount - 1) ? totalSamples : startS + samplesPerBar;
                double sumEnergy = 0.0;
                double prevNorm = 0.0;
                var count = endS - startS;

                for (var s = startS; s < endS; s++)
                {
                    var idx = s * 2;
                    short sample = (short)(pcmBuffer[idx] | (pcmBuffer[idx + 1] << 8));
                    var norm = sample / 32768.0;
                    var hp = norm - prevNorm;
                    prevNorm = norm;
                    // Blend raw level + high-pass delta so speech formants dance cleanly while steady hum stays calm
                    var weighted = (norm * 0.65) + (hp * 0.55);
                    sumEnergy += weighted * weighted;
                }

                var barRms = count > 0 ? MathF.Sqrt((float)(sumEnergy / count)) : 0f;
                // Subtle symmetric center weighting so the 7-bar equalizer looks balanced
                var centerWeight = 1f - MathF.Abs(bar - 3f) * 0.07f;
                var visualBar = Math.Clamp(barRms * 6.2f * centerWeight, 0f, 1f);
                _waveformBars[bar] = visualBar > _waveformBars[bar]
                    ? _waveformBars[bar] * 0.35f + visualBar * 0.65f
                    : _waveformBars[bar] * 0.65f + visualBar * 0.35f;
            }
        }
    }

    private void CleanupResourcesLocked()
    {
        _recording = false;
        _stopping = true;
        Array.Clear(_envelopeBins);
        Array.Clear(_waveformBars);
        _currentRms = 0f;
        _rawRms = 0f;

        var headerSize = Marshal.SizeOf<WaveHdr>();

        if (_hWaveIn != IntPtr.Zero)
        {
            try
            {
                // Strict Win32 order: waveInReset -> waveInUnprepareHeader -> waveInClose
                _ = waveInReset(_hWaveIn);

                if (_headerPtrs is not null)
                {
                    for (var i = 0; i < _headerPtrs.Length; i++)
                    {
                        var ptr = _headerPtrs[i];
                        if (ptr == IntPtr.Zero)
                            continue;

                        var hdr = Marshal.PtrToStructure<WaveHdr>(ptr);
                        if ((hdr.dwFlags & WhdrPrepared) != 0)
                            _ = waveInUnprepareHeader(_hWaveIn, ptr, headerSize);
                    }
                }

                _ = waveInClose(_hWaveIn);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[AudioRecorderInterop.CleanupResourcesLocked] {ex.Message}");
            }
            finally
            {
                _hWaveIn = IntPtr.Zero;
            }
        }

        if (_headerHandles is not null)
        {
            for (var i = 0; i < _headerHandles.Length; i++)
            {
                if (_headerHandles[i].IsAllocated)
                    _headerHandles[i].Free();
            }
            _headerHandles = null;
        }

        if (_bufferHandles is not null)
        {
            for (var i = 0; i < _bufferHandles.Length; i++)
            {
                if (_bufferHandles[i].IsAllocated)
                    _bufferHandles[i].Free();
            }
            _bufferHandles = null;
        }

        _headerPtrs = null;
        _buffers = null;
        _workerTask = null;

        _pcmStream?.Dispose();
        _pcmStream = null;

        _waveEvent?.Dispose();
        _waveEvent = null;
    }

    private static AudioRecorderErrorKind MapOpenError(int mmResult) => mmResult switch
    {
        MmSysErrAllocated => AudioRecorderErrorKind.DeviceBusy,
        MmSysErrNoDriver or MmSysErrBadDeviceId => AudioRecorderErrorKind.NoDevice,
        _ => AudioRecorderErrorKind.AccessDeniedOrFailed
    };

    private static double ComputeNormalizedRms16Bit(byte[] pcmBytes)
    {
        var sampleCount = pcmBytes.Length / 2;
        if (sampleCount == 0)
            return 0.0;

        double sumSquares = 0.0;
        for (var i = 0; i + 1 < pcmBytes.Length; i += 2)
        {
            short sample = (short)(pcmBytes[i] | (pcmBytes[i + 1] << 8));
            double normalized = sample / 32768.0;
            sumSquares += normalized * normalized;
        }

        return Math.Sqrt(sumSquares / sampleCount);
    }

    private static byte[] BuildWavInMemory(byte[] pcmBytes)
    {
        using var wav = new MemoryStream(44 + pcmBytes.Length);
        using (var writer = new BinaryWriter(wav, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + pcmBytes.Length);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));

            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16); // PCM subchunk size
            writer.Write((short)1); // AudioFormat = PCM
            writer.Write(Channels);
            writer.Write(SampleRate);
            writer.Write(BytesPerSecond);
            writer.Write((short)(Channels * BytesPerSample)); // BlockAlign
            writer.Write(BitsPerSample);

            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(pcmBytes.Length);
            writer.Write(pcmBytes);
            writer.Flush();
        }

        return wav.ToArray();
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        StopRecording(discardAudio: true);
        lock (_sync)
        {
            _disposed = true;
            CleanupResourcesLocked();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormatEx
    {
        public short wFormatTag;
        public short nChannels;
        public int nSamplesPerSec;
        public int nAvgBytesPerSec;
        public short nBlockAlign;
        public short wBitsPerSample;
        public short cbSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WaveInCapsW
    {
        public ushort wMid;
        public ushort wPid;
        public uint vDriverVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szPname;
        public uint dwFormats;
        public ushort wChannels;
        public ushort wReserved1;
    }

    [DllImport("winmm.dll")]
    private static extern uint waveInGetNumDevs();

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int waveInGetDevCapsW(uint uDeviceID, out WaveInCapsW pwic, uint cbwic);

    [DllImport("winmm.dll")]
    private static extern int waveInOpen(
        out IntPtr phwi,
        uint uDeviceID,
        ref WaveFormatEx pwfx,
        IntPtr dwCallback,
        IntPtr dwInstance,
        uint fdwOpen);

    [DllImport("winmm.dll")]
    private static extern int waveInPrepareHeader(IntPtr hwi, IntPtr pwh, int cbwh);

    [DllImport("winmm.dll")]
    private static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr pwh, int cbwh);

    [DllImport("winmm.dll")]
    private static extern int waveInAddBuffer(IntPtr hwi, IntPtr pwh, int cbwh);

    [DllImport("winmm.dll")]
    private static extern int waveInStart(IntPtr hwi);

    [DllImport("winmm.dll")]
    private static extern int waveInStop(IntPtr hwi);

    [DllImport("winmm.dll")]
    private static extern int waveInReset(IntPtr hwi);

    [DllImport("winmm.dll")]
    private static extern int waveInClose(IntPtr hwi);
}
