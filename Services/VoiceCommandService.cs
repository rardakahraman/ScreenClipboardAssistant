using System.Diagnostics;
using ScreenClipboardAssistant.Data;
using ScreenClipboardAssistant.Interop;

namespace ScreenClipboardAssistant.Services;

public enum VoiceVadState
{
    Idle = 0,
    WaitingForSpeech = 1,
    SpeechDetected = 2,
    TrailingSilence = 3
}

public sealed record VoiceTranscriptionOutcome(
    bool Success,
    string Transcript,
    string? Notice,
    bool IsWarning = false);

/// <summary>
/// Manages toggle click-to-speak recording lifecycle (max 40 s), adaptive RMS silence auto-stop (VAD),
/// silence/short-clip quota protection, and immediate microphone handle release on stop, cancel, or dispose.
/// Idle CPU cost is 0%: timer runs strictly while actively recording.
/// </summary>
public sealed class VoiceCommandService : IDisposable
{
    public const int MaxDurationSeconds = 40;
    public const int MinUsefulDurationMs = 400;
    public const double MinRmsSilenceThreshold = 0.0045;

    private const int TickIntervalMs = 100;
    private const int NoiseCalibrationMs = 300;
    private const int NoSpeechTimeoutMs = 4800;
    private const int MinSpeechBeforeAutoStopMs = 250;
    private const int TrailingSilenceStopMs = 1700;

    private AudioRecorderInterop? _recorder;
    private readonly System.Windows.Forms.Timer _durationTimer;
    private readonly Stopwatch _clock = new();
    private readonly float[] _vadScratchBars = new float[AudioRecorderInterop.WaveformBarCount];

    private bool _autoStopOnSilence = true;
    private int _micSensitivity = 50;
    private int _trailingSilenceStopMs = TrailingSilenceStopMs;
    private VoiceVadState _vadState = VoiceVadState.Idle;
    private float _noiseFloorSum;
    private int _noiseFloorSamples;
    private float _noiseFloorRms;
    private double _speechAccumulatedMs;
    private long _silenceStartedAtMs = -1;
    private int _lastReportedSec = -1;
    private bool _disposed;

    public event Action<int, int>? RecordingTick;
    public event Action? MaxDurationReached;

    /// <summary>
    /// Fired when VAD auto-stops recording: <c>true</c> if speech was captured (proceed to transcribe),
    /// <c>false</c> if no speech was detected within timeout (skip API and notify silently).
    /// </summary>
    public event Action<bool>? SilenceAutoStopTriggered;

    public bool IsRecording => _recorder is { IsRecording: true };
    public VoiceVadState VadState => _vadState;

    /// <summary>0..1 subtle progress of silence/no-speech countdown for the thin 2px bubble bar.</summary>
    public float SilenceCountdownProgress { get; private set; }

    public VoiceCommandService()
    {
        _durationTimer = new System.Windows.Forms.Timer { Interval = TickIntervalMs };
        _durationTimer.Tick += OnDurationTick;
    }

    public bool TryCopyWaveformBarsSnapshot(Span<float> dest, out float rms)
    {
        var recorder = _recorder;
        if (recorder is { IsRecording: true })
        {
            recorder.CopyWaveformBarsSnapshot(dest, out rms);
            return true;
        }

        dest.Clear();
        rms = 0f;
        return false;
    }

    public bool TryCopyEnvelopeSnapshot(Span<float> destination, out float rms)
    {
        var recorder = _recorder;
        if (recorder is { IsRecording: true })
        {
            recorder.CopyEnvelopeSnapshot(destination, out rms);
            return true;
        }

        destination.Clear();
        rms = 0f;
        return false;
    }

    public (bool Started, string? ErrorMessage) StartRecording(
        bool autoStopOnSilence = true,
        int deviceIndex = -1,
        int micSensitivity = 50,
        double silenceAutoSendSeconds = 1.7)
    {
        if (_disposed)
            return (false, LocalizationService.T("VoiceMicFailed"));

        if (IsRecording)
            return (true, null);

        ReleaseRecorder();
        ResetVadState();

        var recorder = new AudioRecorderInterop();
        var (started, errorKind, detail) = recorder.StartRecording(deviceIndex);
        if (!started)
        {
            recorder.Dispose();
            Debug.WriteLine($"[VoiceCommandService.StartRecording] {errorKind}: {detail}");
            return (false, MapRecorderError(errorKind));
        }

        _recorder = recorder;
        _autoStopOnSilence = autoStopOnSilence;
        _micSensitivity = Math.Clamp(micSensitivity, 10, 100);
        _trailingSilenceStopMs = (int)Math.Round(Math.Clamp(silenceAutoSendSeconds, 1.0, 3.5) * 1000.0);
        _vadState = VoiceVadState.WaitingForSpeech;
        _lastReportedSec = 0;
        _clock.Restart();
        _durationTimer.Start();
        RecordingTick?.Invoke(0, MaxDurationSeconds);
        return (true, null);
    }

    public void CancelRecording()
    {
        _durationTimer.Stop();
        _clock.Reset();
        ResetVadState();
        ReleaseRecorder();
    }

    public AudioCaptureResult StopAndCollectAudio()
    {
        _durationTimer.Stop();
        _clock.Reset();
        ResetVadState();

        var recorder = _recorder;
        _recorder = null;
        if (recorder is null)
            return new AudioCaptureResult(false, null, 0, 0.0);

        try
        {
            return recorder.StopRecording(discardAudio: false);
        }
        finally
        {
            recorder.Dispose();
        }
    }

    public async Task<VoiceTranscriptionOutcome> StopAndTranscribeAsync(
        GeminiService geminiService,
        SettingsStore settingsStore,
        CancellationToken cancellationToken = default)
    {
        var capture = StopAndCollectAudio();
        return await TranscribeCapturedAudioAsync(capture, geminiService, settingsStore, cancellationToken);
    }

    public static async Task<VoiceTranscriptionOutcome> TranscribeCapturedAudioAsync(
        AudioCaptureResult capture,
        GeminiService geminiService,
        SettingsStore settingsStore,
        CancellationToken cancellationToken = default)
    {
        if (!capture.Success || capture.WavBytes is null || capture.WavBytes.Length == 0)
            return new VoiceTranscriptionOutcome(false, string.Empty, LocalizationService.T("VoiceCancelled"), IsWarning: false);

        if (capture.DurationMs < MinUsefulDurationMs || capture.RmsLevel < MinRmsSilenceThreshold)
            return new VoiceTranscriptionOutcome(false, string.Empty, LocalizationService.T("VoiceNoSpeechDetected"), IsWarning: true);

        var apiKey = settingsStore.GetEffectiveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
            return new VoiceTranscriptionOutcome(false, string.Empty, LocalizationService.T("VoiceMissingApiKey"), IsWarning: true);

        var modelName = settingsStore.Load().ModelName;
        var (ok, text, error) = await geminiService.TranscribeAudioAsync(capture.WavBytes, apiKey, modelName, cancellationToken);
        if (!ok || string.IsNullOrWhiteSpace(text))
        {
            var msg = string.IsNullOrWhiteSpace(error) ? LocalizationService.T("VoiceNoSpeechDetected") : error;
            return new VoiceTranscriptionOutcome(false, string.Empty, msg, IsWarning: true);
        }

        return new VoiceTranscriptionOutcome(true, text.Trim(), null, IsWarning: false);
    }

    private void OnDurationTick(object? sender, EventArgs e)
    {
        if (_disposed || !IsRecording)
        {
            _durationTimer.Stop();
            return;
        }

        var elapsedMs = _clock.ElapsedMilliseconds;
        var elapsedSec = (int)(elapsedMs / 1000);
        if (elapsedSec != _lastReportedSec)
        {
            _lastReportedSec = elapsedSec;
            RecordingTick?.Invoke(Math.Min(elapsedSec, MaxDurationSeconds), MaxDurationSeconds);
        }

        if (elapsedSec >= MaxDurationSeconds)
        {
            _durationTimer.Stop();
            MaxDurationReached?.Invoke();
            return;
        }

        if (!_autoStopOnSilence)
        {
            SilenceCountdownProgress = 0f;
            return;
        }

        EvaluateVadTick(elapsedMs);
    }

    private void EvaluateVadTick(long elapsedMs)
    {
        if (!TryCopyWaveformBarsSnapshot(_vadScratchBars, out var rawRms))
            return;

        // 1. Calibrate ambient noise floor over first ~300 ms
        if (elapsedMs <= NoiseCalibrationMs)
        {
            _noiseFloorSum += rawRms;
            _noiseFloorSamples++;
            _noiseFloorRms = _noiseFloorSamples > 0 ? (_noiseFloorSum / _noiseFloorSamples) : 0.003f;
            SilenceCountdownProgress = 0f;
            return;
        }

        var enterThreshold = AudioRecorderInterop.ComputeSpeechThresholdFromSensitivity(_micSensitivity, _noiseFloorRms);
        var holdThreshold = enterThreshold * 0.72f;
        var isSpeakingNow = _vadState == VoiceVadState.SpeechDetected
            ? rawRms >= holdThreshold
            : rawRms >= enterThreshold;

        if (isSpeakingNow)
        {
            _speechAccumulatedMs += TickIntervalMs;
            _silenceStartedAtMs = -1;
            SilenceCountdownProgress = 0f;
            _vadState = VoiceVadState.SpeechDetected;
            return;
        }

        // Not currently speaking
        if (_speechAccumulatedMs < MinSpeechBeforeAutoStopMs)
        {
            _vadState = VoiceVadState.WaitingForSpeech;
            var waitElapsed = Math.Max(0, elapsedMs - NoiseCalibrationMs);
            SilenceCountdownProgress = Math.Clamp(waitElapsed / (float)(NoSpeechTimeoutMs - NoiseCalibrationMs), 0f, 1f);
            if (elapsedMs >= NoSpeechTimeoutMs)
            {
                _durationTimer.Stop();
                SilenceAutoStopTriggered?.Invoke(false);
            }
            return;
        }

        // User already spoke >= 250 ms; track trailing silence
        _vadState = VoiceVadState.TrailingSilence;
        if (_silenceStartedAtMs < 0)
            _silenceStartedAtMs = elapsedMs;

        var silenceDuration = elapsedMs - _silenceStartedAtMs;
        SilenceCountdownProgress = Math.Clamp(silenceDuration / (float)_trailingSilenceStopMs, 0f, 1f);
        if (silenceDuration >= _trailingSilenceStopMs)
        {
            _durationTimer.Stop();
            SilenceAutoStopTriggered?.Invoke(true);
        }
    }

    private void ResetVadState()
    {
        _vadState = VoiceVadState.Idle;
        _noiseFloorSum = 0f;
        _noiseFloorSamples = 0;
        _noiseFloorRms = 0f;
        _speechAccumulatedMs = 0.0;
        _silenceStartedAtMs = -1;
        _lastReportedSec = -1;
        SilenceCountdownProgress = 0f;
    }

    private void ReleaseRecorder()
    {
        var recorder = _recorder;
        _recorder = null;
        if (recorder is not null)
        {
            try
            {
                recorder.StopRecording(discardAudio: true);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[VoiceCommandService.ReleaseRecorder] {ex.Message}");
            }
            finally
            {
                recorder.Dispose();
            }
        }
    }

    private static string MapRecorderError(AudioRecorderErrorKind kind) => kind switch
    {
        AudioRecorderErrorKind.NoDevice => LocalizationService.T("VoiceMicNoDevice"),
        AudioRecorderErrorKind.DeviceBusy => LocalizationService.T("VoiceMicBusy"),
        _ => LocalizationService.T("VoiceMicPermissionOrError")
    };

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _durationTimer.Stop();
        _durationTimer.Dispose();
        ResetVadState();
        ReleaseRecorder();
    }
}
