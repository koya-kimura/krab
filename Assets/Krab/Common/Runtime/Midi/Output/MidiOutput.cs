using System;
using System.Collections.Concurrent;
using System.Threading;
using RtMidi;
using UnityEngine;

namespace Krab.Common.Midi.Output
{
    /// <summary>Owns the RtMidi output port. Native calls stay on the worker thread.</summary>
    public sealed class MidiOutput : MonoBehaviour, IMidiOutput
    {
        [SerializeField] private string _portNameFilter = "APC mini mk2";
        [SerializeField, Min(0.5f)] private float _reconnectInterval = 2f;

        // How long closing waits for the last messages (LEDs off) to go out.
        private const int SendLastTimeout = 200;

        private readonly ConcurrentQueue<byte[]> _queue = new();
        private Thread _worker;
        private WorkerState _workerState;
        private volatile bool _connected;
        private volatile string _portName;
        private volatile string _lastError;
        private bool _lastPublishedConnection;
        // Counts the ports opened, so a reconnect between two frames (off and on again) is still published.
        private volatile int _opened;
        private int _lastPublishedOpened;

        public bool IsConnected => _connected;
        public string PortName => _portName;
        public string LastError => _lastError;

        /// <summary>Raised on the Unity main thread after an output port connects or disconnects.</summary>
        public event Action<bool> ConnectionChanged;

        /// <summary>
        /// Raised on the Unity main thread as the port is about to close (disabled, Play stopped): messages sent from
        /// it still go out.
        /// </summary>
        public event Action Closing;

        private void Update()
        {
            StartWorkerIfStopped();

            var opened = _opened;
            if (_lastPublishedConnection == _connected && _lastPublishedOpened == opened) return;

            // Reopened since the last frame: tell of the loss first, so the LEDs are all sent again.
            if (_lastPublishedConnection && _connected && _lastPublishedOpened != opened) ConnectionChanged?.Invoke(false);
            _lastPublishedConnection = _connected;
            _lastPublishedOpened = opened;
            ConnectionChanged?.Invoke(_connected);
        }

        private void OnEnable()
        {
            StartWorkerIfStopped();
        }

        private void OnDisable()
        {
            // What is queued (with what Closing sends) goes out first, for a short while at most.
            Closing?.Invoke();
            _workerState?.StopWhenSent();
            _worker?.Join(SendLastTimeout);
            _workerState?.Stop();
            // A native driver may block; never stall the Unity main thread indefinitely.
            _worker?.Join(100);
            while (_queue.TryDequeue(out _))
            {
            }
        }

        private void OnDestroy()
        {
            _workerState?.Stop();
        }

        public void SendNoteOn(int noteNumber, int velocity, int channel = 0)
        {
            ValidateDataByte(noteNumber, nameof(noteNumber));
            ValidateDataByte(velocity, nameof(velocity));
            ValidateChannel(channel);

            Span<byte> message = stackalloc byte[3];
            message[0] = (byte)(0x90 | channel);
            message[1] = (byte)noteNumber;
            message[2] = (byte)velocity;
            SendRaw(message);
        }

        public void SendNoteOff(int noteNumber, int channel = 0)
        {
            ValidateDataByte(noteNumber, nameof(noteNumber));
            ValidateChannel(channel);

            Span<byte> message = stackalloc byte[3];
            message[0] = (byte)(0x80 | channel);
            message[1] = (byte)noteNumber;
            message[2] = 0;
            SendRaw(message);
        }

        public void SendCc(int number, int value, int channel = 0)
        {
            ValidateDataByte(number, nameof(number));
            ValidateDataByte(value, nameof(value));
            ValidateChannel(channel);

            Span<byte> message = stackalloc byte[3];
            message[0] = (byte)(0xb0 | channel);
            message[1] = (byte)number;
            message[2] = (byte)value;
            SendRaw(message);
        }

        public void SendRaw(ReadOnlySpan<byte> message)
        {
            var state = _workerState;
            if (message.IsEmpty || !_connected || state == null || state.IsStopped) return;

            _queue.Enqueue(message.ToArray());
            // When the driver is slow, recent LED state wins over stale frames.
            while (_queue.Count > 512) _queue.TryDequeue(out _);

            state.Wake();
        }

        private void StartWorkerIfStopped()
        {
            if (_worker != null && _worker.IsAlive) return;

            var state = new WorkerState();
            _workerState = state;
            _worker = new Thread(() => WorkerLoop(state)) { IsBackground = true, Name = "Krab MIDI Output" };
            _worker.Start();
        }

        private static void ValidateDataByte(int value, string name)
        {
            if (value is < 0 or > 127) throw new ArgumentOutOfRangeException(name);
        }

        private static void ValidateChannel(int channel)
        {
            if (channel is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(channel));
        }

        private void WorkerLoop(WorkerState state)
        {
            MidiOut port = null;
            var portCount = -1;
            var nextCheck = DateTime.UtcNow;
            try
            {
                while (!state.IsStopped)
                {
                    if (port == null)
                    {
                        if (state.StopsWhenSent) break;

                        try
                        {
                            port = OpenPort();
                            if (port != null)
                            {
                                portCount = port.PortCount;
                                nextCheck = DateTime.UtcNow.AddSeconds(Mathf.Max(0.5f, _reconnectInterval));
                                _opened++;
                                _connected = true;
                                _lastError = null;
                            }
                        }
                        catch (Exception error)
                        {
                            _lastError = error.Message;
                            port?.Dispose();
                            port = null;
                        }

                        if (port == null)
                        {
                            state.Wait(Mathf.RoundToInt(Mathf.Max(0.5f, _reconnectInterval) * 1000));
                            continue;
                        }
                    }

                    while (!state.IsStopped && _queue.TryDequeue(out var bytes))
                    {
                        try
                        {
                            if (port.SendMessage(bytes) >= 0) continue;

                            _lastError = port.IsOk ? "MIDI send failed" : port.Error;
                        }
                        catch (Exception error)
                        {
                            _lastError = error.Message;
                        }

                        _connected = false;
                        _portName = null;
                        port.Dispose();
                        port = null;
                        while (_queue.TryDequeue(out _))
                        {
                        }

                        break;
                    }

                    if (state.StopsWhenSent && _queue.IsEmpty) break;

                    // Unplugged and plugged in again: sending to the old port does not always fail, so the ports are
                    // looked at now and then, and when they changed (or ours is gone) it is opened again.
                    if (port != null && DateTime.UtcNow >= nextCheck)
                    {
                        nextCheck = DateTime.UtcNow.AddSeconds(Mathf.Max(0.5f, _reconnectInterval));
                        if (PortsChanged(portCount))
                        {
                            _connected = false;
                            _portName = null;
                            port.Dispose();
                            port = null;
                            continue;
                        }
                    }

                    state.Wait(50);
                }
            }
            finally
            {
                _connected = false;
                _portName = null;
                port?.Dispose();
                state.Dispose();
            }
        }

        private MidiOut OpenPort()
        {
            var port = MidiOut.Create(Api.Unspecified, "Krab");
            try
            {
                if (port.IsInvalid)
                {
                    port.Dispose();
                    _lastError = "Could not create a MIDI output port.";
                    return null;
                }

                var filter = _portNameFilter ?? string.Empty;
                var index = FindPortIndex(port, filter);
                if (index < 0)
                {
                    _lastError = $"MIDI output port not found: {filter}";
                    port.Dispose();
                    return null;
                }

                var name = port.GetPortName(index);
                port.OpenPort(index, "Krab MIDI Output");
                if (port.IsOk)
                {
                    _portName = name;
                    return port;
                }

                _lastError = port.Error;
                port.Dispose();
                return null;
            }
            catch
            {
                port.Dispose();
                throw;
            }
        }

        // Whether the output ports differ in number from when ours opened, or ours is no longer among them. A new
        // probe each time (as OpenPort makes a new port each try), so the list is the system's as it is now.
        private bool PortsChanged(int portCount)
        {
            try
            {
                using var probe = MidiOut.Create(Api.Unspecified, "Krab Probe");
                if (probe.IsInvalid) return false;

                return probe.PortCount != portCount || FindPortIndex(probe, _portNameFilter ?? string.Empty) < 0;
            }
            catch (Exception error)
            {
                _lastError = error.Message;
                return false;
            }
        }

        // Windows lists extra ports of a multi-port device as "MIDIOUT2 (APC mini mk2)".
        // Prefer the primary port, which is the one that drives the LEDs.
        private static int FindPortIndex(MidiOut port, string filter)
        {
            var fallback = -1;
            for (var index = 0; index < port.PortCount; index++)
            {
                var name = port.GetPortName(index);
                if (string.IsNullOrEmpty(name) ||
                    name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;

                if (!name.StartsWith("MIDIOUT", StringComparison.OrdinalIgnoreCase)) return index;
                if (fallback < 0) fallback = index;
            }

            return fallback;
        }

        private sealed class WorkerState : IDisposable
        {
            private readonly AutoResetEvent _wake = new(false);
            private readonly object _sync = new();
            private volatile bool _stopped;
            private volatile bool _stopWhenSent;
            private bool _disposed;

            public bool IsStopped => _stopped;
            public bool StopsWhenSent => _stopWhenSent;

            public void Wake()
            {
                lock (_sync)
                {
                    if (!_disposed) _wake.Set();
                }
            }

            // Stops once the queue is empty (or at once without a port).
            public void StopWhenSent()
            {
                _stopWhenSent = true;
                Wake();
            }

            public void Stop()
            {
                _stopped = true;
                Wake();
            }

            public void Wait(int milliseconds)
            {
                _wake.WaitOne(milliseconds);
            }

            public void Dispose()
            {
                lock (_sync)
                {
                    if (_disposed) return;
                    _disposed = true;
                    _wake.Dispose();
                }
            }
        }
    }
}
