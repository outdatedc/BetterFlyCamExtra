using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace BetterFlyCamControls
{
    public sealed partial class BetterFlyCamControlsMod
    {
        private float _nextFlightPathUiUpdate;

        private string FlightPathFilePath
        {
            get
            {
                return Path.Combine(
                    Path.Combine(Environment.CurrentDirectory, "UserData"),
                    FlightPathFileName);
            }
        }

        private void ToggleFlightPathRecording()
        {
            if (_flightPathRecording)
            {
                _flightPathRecording = false;
                SetStatus("Flight path recording stopped.");
                RefreshExtrasUi();
                return;
            }

            EnsureLocalFlyCamPlayer();
            if (_flyCamPlayerTransform == null)
            {
                SetStatus("Enter FlyCam mode before recording a path.");
                return;
            }

            _flightPathPlaying = false;
            _flightPath.Clear();
            _flightPathRecording = true;
            _flightPathStartTime = Time.unscaledTime;
            _nextFlightPathSampleTime = _flightPathStartTime;
            RecordFlightPathSample();
            SetStatus("Recording camera path...");
            RefreshExtrasUi();
            if (_menuOpen)
                SetMenuOpen(false);
        }

        private void ToggleFlightPathPlayback()
        {
            if (_flightPathPlaying)
            {
                _flightPathPlaying = false;
                SetStatus("Flight path playback stopped.");
                RefreshExtrasUi();
                return;
            }

            if (_flightPathRecording)
                _flightPathRecording = false;
            if (_flightPath.Count < 2)
            {
                SetStatus("Record or load a path with at least two samples first.");
                RefreshExtrasUi();
                return;
            }

            EnsureLocalFlyCamPlayer();
            if (_flyCamPlayerTransform == null)
            {
                SetStatus("Enter FlyCam mode before playing a path.");
                return;
            }

            _flightPathPlaying = true;
            _flightPathPlaybackIndex = 0;
            _flightPathPlaybackStartTime = Time.unscaledTime;
            SetStatus("Playing recorded camera path.");
            RefreshExtrasUi();
            if (_menuOpen)
                SetMenuOpen(false);
        }

        private void UpdateFlightPath()
        {
            if (_flightPathRecording)
            {
                if (_flyCamPlayerTransform == null)
                {
                    _flightPathRecording = false;
                    SetStatus("Recording stopped because the local flycam is unavailable.");
                    RefreshExtrasUi();
                }
                else if (Time.unscaledTime >= _nextFlightPathSampleTime)
                {
                    RecordFlightPathSample();
                }
            }

            if (_flightPathPlaying)
                UpdateFlightPathPlayback();

            if (_flightPathRecording &&
                Time.unscaledTime >= _nextFlightPathUiUpdate)
            {
                _nextFlightPathUiUpdate = Time.unscaledTime + 0.5f;
                RefreshExtrasUi();
            }
        }

        private void RecordFlightPathSample()
        {
            if (_flightPath.Count >= MaximumFlightPathSamples)
            {
                _flightPathRecording = false;
                SetStatus("Recording stopped at the 10-minute safety limit.");
                RefreshExtrasUi();
                return;
            }

            _flightPath.Add(new FlightPathSample(
                Mathf.Max(0f, Time.unscaledTime - _flightPathStartTime),
                _flyCamPlayerTransform.position,
                _flyCamPlayerTransform.rotation));
            _nextFlightPathSampleTime = Time.unscaledTime + FlightPathSampleInterval;
        }

        private void UpdateFlightPathPlayback()
        {
            if (_flyCamPlayerTransform == null || _flightPath.Count < 2)
            {
                _flightPathPlaying = false;
                SetStatus("Playback stopped because the local flycam is unavailable.");
                RefreshExtrasUi();
                return;
            }

            float elapsed = Time.unscaledTime - _flightPathPlaybackStartTime;
            FlightPathSample finalSample = _flightPath[_flightPath.Count - 1];
            if (elapsed >= finalSample.Time)
            {
                _flyCamPlayerTransform.SetPositionAndRotation(
                    finalSample.Position,
                    finalSample.Rotation);
                _flightPathPlaying = false;
                SetStatus("Flight path playback finished.");
                RefreshExtrasUi();
                return;
            }

            while (_flightPathPlaybackIndex < _flightPath.Count - 2 &&
                _flightPath[_flightPathPlaybackIndex + 1].Time < elapsed)
            {
                _flightPathPlaybackIndex++;
            }

            FlightPathSample current = _flightPath[_flightPathPlaybackIndex];
            FlightPathSample next = _flightPath[_flightPathPlaybackIndex + 1];
            float duration = next.Time - current.Time;
            float amount = duration <= 0f
                ? 1f
                : Mathf.Clamp01((elapsed - current.Time) / duration);
            _flyCamPlayerTransform.SetPositionAndRotation(
                Vector3.Lerp(current.Position, next.Position, amount),
                Quaternion.Slerp(current.Rotation, next.Rotation, amount));
        }

        private void SaveFlightPath()
        {
            if (_flightPathRecording)
                _flightPathRecording = false;
            if (_flightPath.Count < 2)
            {
                SetStatus("Record a path with at least two samples before saving.");
                RefreshExtrasUi();
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(FlightPathFilePath);
                if (!Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                StringBuilder contents = new StringBuilder();
                contents.AppendLine("time,x,y,z,qx,qy,qz,qw");
                for (int i = 0; i < _flightPath.Count; i++)
                {
                    FlightPathSample sample = _flightPath[i];
                    contents.Append(sample.Time.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.Append(sample.Position.x.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.Append(sample.Position.y.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.Append(sample.Position.z.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.Append(sample.Rotation.x.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.Append(sample.Rotation.y.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.Append(sample.Rotation.z.ToString("R", CultureInfo.InvariantCulture));
                    contents.Append(',');
                    contents.AppendLine(sample.Rotation.w.ToString("R", CultureInfo.InvariantCulture));
                }

                File.WriteAllText(FlightPathFilePath, contents.ToString());
                SetStatus("Saved " + _flightPath.Count.ToString(CultureInfo.InvariantCulture) +
                    " samples to UserData\\" + FlightPathFileName + ".");
                LoggerInstance.Msg("Saved flycam path to " + FlightPathFilePath);
            }
            catch (IOException exception)
            {
                LoggerInstance.Error("Could not save the flycam path: " + exception.Message);
                SetStatus("Could not save the path: " + exception.Message);
            }
            catch (UnauthorizedAccessException exception)
            {
                LoggerInstance.Error("Could not save the flycam path: " + exception.Message);
                SetStatus("Could not save the path: " + exception.Message);
            }

            RefreshExtrasUi();
        }

        private void LoadFlightPath()
        {
            if (_flightPathRecording || _flightPathPlaying)
                StopFlightPath();

            try
            {
                if (!File.Exists(FlightPathFilePath))
                {
                    SetStatus("No saved path found at UserData\\" + FlightPathFileName + ".");
                    return;
                }

                string[] lines = File.ReadAllLines(FlightPathFilePath);
                System.Collections.Generic.List<FlightPathSample> loaded =
                    new System.Collections.Generic.List<FlightPathSample>();
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 ||
                        (i == 0 && line.StartsWith("time,", StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    string[] parts = line.Split(',');
                    float[] values = new float[8];
                    if (parts.Length != values.Length)
                        throw new InvalidDataException("Invalid path data on line " + (i + 1) + ".");

                    for (int p = 0; p < values.Length; p++)
                    {
                        if (!float.TryParse(
                            parts[p],
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out values[p]) ||
                            float.IsNaN(values[p]) ||
                            float.IsInfinity(values[p]))
                        {
                            throw new InvalidDataException(
                                "Invalid numeric value on line " + (i + 1) + ".");
                        }
                    }

                    if (values[0] < 0f ||
                        (loaded.Count > 0 && values[0] <= loaded[loaded.Count - 1].Time))
                    {
                        throw new InvalidDataException(
                            "Path sample times must increase on line " + (i + 1) + ".");
                    }

                    loaded.Add(new FlightPathSample(
                        values[0],
                        new Vector3(values[1], values[2], values[3]),
                        new Quaternion(values[4], values[5], values[6], values[7])));
                    if (loaded.Count > MaximumFlightPathSamples)
                        throw new InvalidDataException("The saved path exceeds the 10-minute safety limit.");
                }

                if (loaded.Count < 2)
                    throw new InvalidDataException("The saved path must contain at least two samples.");

                _flightPath.Clear();
                _flightPath.AddRange(loaded);
                SetStatus("Loaded " + _flightPath.Count.ToString(CultureInfo.InvariantCulture) +
                    " camera path samples.");
                LoggerInstance.Msg("Loaded flycam path from " + FlightPathFilePath);
            }
            catch (IOException exception)
            {
                LoggerInstance.Error("Could not load the flycam path: " + exception.Message);
                SetStatus("Could not load the path: " + exception.Message);
            }
            catch (InvalidDataException exception)
            {
                LoggerInstance.Error("Could not load the flycam path: " + exception.Message);
                SetStatus("Invalid path file: " + exception.Message);
            }
            catch (UnauthorizedAccessException exception)
            {
                LoggerInstance.Error("Could not load the flycam path: " + exception.Message);
                SetStatus("Could not load the path: " + exception.Message);
            }

            RefreshExtrasUi();
        }

        private void StopFlightPath()
        {
            _flightPathRecording = false;
            _flightPathPlaying = false;
            RefreshExtrasUi();
        }
    }
}
