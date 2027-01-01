using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RemoteMonitorLink
{
    internal static class LinkSelfTest
    {
        internal static void Run()
        {
            MachineStatus.Capture().Validate();
            ProcessInventory.RunSelfTest();
            PowerSiObservation.SelfTest();
            PowerSiReport.RunSelfTest();
            PowerSiScreenCapture.SelfTest();
            OutputPaneImage.SelfTest();
            TranscriptComparison.SelfTest();
            LocalVisionClient.SelfTest();
            PowerSiVision.SelfTest();
            TestMalformedParsing();
            KeepAwake.SelfTest();

            string directory = Path.Combine(Path.GetTempPath(), "RemoteMonitorLink-" + Guid.NewGuid().ToString("N"));
            string identityPath = Path.Combine(directory, "identity.dat");
            Directory.CreateDirectory(directory);
            try
            {
                string persistedPin, persistedToken;
                using (SlaveIdentity first = SlaveIdentity.LoadOrCreate(identityPath))
                {
                    persistedPin = first.Pin;
                    persistedToken = first.Token;
                }

                using (SlaveIdentity transient = SlaveIdentity.Create())
                {
                    if (transient.Pin == persistedPin || transient.Token == persistedToken)
                        throw new InvalidOperationException("Transient identity reuse failed.");
                }

                using (SlaveIdentity identity = SlaveIdentity.LoadOrCreate(identityPath))
                {
                    if (identity.Pin != persistedPin || identity.Token != persistedToken)
                        throw new InvalidOperationException("Identity persistence failed.");
                    TestLoopback(identity);
                    TestReportLoopback(identity);
                    TestCollectFailureIsolation(identity);
                    TestListenerRecovery(identity);
                    TestMasterDisconnect(identity);
                    TestLargeReportTls(identity);
                    TestActiveCancellation(identity);
                    TestDeadline(identity);
                }
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        private static void TestLoopback(SlaveIdentity identity)
        {
            var server = new StatusServer(identity, IPAddress.Loopback, 0);
            int sentCount = 0;
            int rejectedCount = 0;
            server.Activity += delegate(string code)
            {
                if (code == "STATUS_SENT") Interlocked.Increment(ref sentCount);
                if (code == "CLIENT_REJECTED") Interlocked.Increment(ref rejectedCount);
            };
            try
            {
                server.Start();
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, server.Port));
                MachineStatus status = StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult();
                status.Validate();
                if (status.Processes == null || status.PowerSiOnly || status.PowerSi != null || status.PowerSiReport != null)
                    throw new InvalidOperationException("Process snapshot scope was invalid over TLS.");

                MachineStatus powerSi = StatusClient.QueryAsync(endpoint, CancellationToken.None, true).GetAwaiter().GetResult();
                powerSi.Validate();
                if (powerSi.Processes == null || !powerSi.PowerSiOnly || powerSi.PowerSi == null || !powerSi.PowerSi.IsVision ||
                    powerSi.PowerSiReport != null || powerSi.PowerSi.Code != "VISION_NOT_CONFIGURED" ||
                    powerSi.PowerSi.LocalImage != null || powerSi.PowerSi.LocalEvidence != null)
                    throw new InvalidOperationException("PowerSI snapshot missing over TLS.");
                foreach (ProcessState item in powerSi.Processes.Items)
                    if (!ProcessInventory.IsPowerSiName(item.Name))
                        throw new InvalidOperationException("PowerSI query returned an unrelated process.");

                string badPin = (endpoint.Pin[0] == '0' ? "1" : "0") + endpoint.Pin.Substring(1);
                ExpectFailure<AuthenticationException>(() => StatusClient.QueryAsync(
                    SlaveEndpoint.Parse(LinkProtocol.CreatePairing(endpoint.Address, endpoint.Port, badPin, endpoint.Token)),
                    CancellationToken.None), "Wrong certificate pin was accepted.");

                string badToken;
                using (SlaveIdentity other = SlaveIdentity.Create()) badToken = other.Token;
                ExpectFailure<IOException>(() => StatusClient.QueryAsync(
                    SlaveEndpoint.Parse(LinkProtocol.CreatePairing(endpoint.Address, endpoint.Port, endpoint.Pin, badToken)),
                    CancellationToken.None, true), "Wrong shared token was accepted.");

                if (server.Completion.IsCompleted)
                    throw new InvalidOperationException("Rejected client stopped the status server.");
                StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult().Validate();
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref sentCount) == 3, 1000) ||
                    Volatile.Read(ref rejectedCount) != 2)
                    throw new InvalidOperationException("Status server activity accounting failed.");
            }
            finally
            {
                server.Dispose();
                if (!server.Completion.Wait(2000))
                    throw new InvalidOperationException("Status server did not stop promptly.");
            }
        }

        private static void TestReportLoopback(SlaveIdentity identity)
        {
            var calls = 0;
            ProcessInventory callbackInventory = null;
            ProcessInventory observedInventory = null;
            Func<ProcessInventory, CancellationToken, Task<PowerSiReport>> collect = delegate(
                ProcessInventory inventory, CancellationToken cancellation)
            {
                cancellation.ThrowIfCancellationRequested();
                Interlocked.Increment(ref calls);
                callbackInventory = inventory;
                var report = new PowerSiReport
                {
                    CapturedUtc = DateTime.UtcNow,
                    SessionId = inventory.SessionId,
                    Omitted = inventory.Omitted,
                    Unreadable = inventory.Unreadable,
                    Partial = inventory.Omitted != 0 || inventory.Unreadable != 0,
                    Targets = inventory.Items.Select(item => new PowerSiTargetReport
                    {
                        Pid = item.Pid,
                        StartUtcTicks = item.StartUtcTicks,
                        ProcessName = item.FullName ?? item.Name,
                        State = "NOT_ATTEMPTED",
                        Source = "NONE",
                        Code = "SELF_TEST_NOT_ATTEMPTED"
                    }).ToArray()
                };
                return Task.FromResult(report);
            };

            var server = new StatusServer(identity, IPAddress.Loopback, 0, null, collect);
            server.StatusCaptured += delegate(MachineStatus captured)
            {
                if (captured.PowerSiReport != null) observedInventory = captured.Processes;
            };
            try
            {
                server.Start();
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, server.Port));
                StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult().Validate();
                if (Volatile.Read(ref calls) != 0)
                    throw new InvalidOperationException("PowerSI callback ran for a STATUS request.");

                string badToken;
                using (SlaveIdentity other = SlaveIdentity.Create()) badToken = other.Token;
                ExpectFailure<IOException>(() => StatusClient.QueryAsync(
                    SlaveEndpoint.Parse(LinkProtocol.CreatePairing(endpoint.Address, endpoint.Port, endpoint.Pin, badToken)),
                    CancellationToken.None, true), "Wrong token reached the PowerSI callback.");
                if (Volatile.Read(ref calls) != 0)
                    throw new InvalidOperationException("Unauthenticated PowerSI callback ran.");

                MachineStatus status = StatusClient.QueryAsync(
                    endpoint, CancellationToken.None, true).GetAwaiter().GetResult();
                if (Volatile.Read(ref calls) != 1 || status.PowerSiReport == null || status.PowerSi != null ||
                    status.PowerSiReport.Targets.Length != status.Processes.Items.Length ||
                    !ReferenceEquals(callbackInventory, observedInventory) ||
                    status.Processes.Items.Any(item => item.HasWindow || item.AgeSeconds.HasValue ||
                        item.WorkingSetMiB.HasValue || item.CpuPermille.HasValue))
                    throw new InvalidOperationException("Authenticated PS4 callback did not round-trip.");
            }
            finally
            {
                server.Dispose();
                if (!server.Completion.Wait(2000))
                    throw new InvalidOperationException("PS4 status server did not stop promptly.");
            }
        }

        // D4: a failing PowerSI collection callback ends that one connection; the accept loop must survive.
        private static void TestCollectFailureIsolation(SlaveIdentity identity)
        {
            var calls = 0;
            Func<ProcessInventory, CancellationToken, Task<PowerSiReport>> collect = delegate(
                ProcessInventory inventory, CancellationToken cancellation)
            {
                if (Interlocked.Increment(ref calls) == 1) throw new InvalidOperationException("collect boom");
                throw new InvalidOperationException("Unexpected second PowerSI collection.");
            };

            int collectFailed = 0, rejected = 0, stopped = 0;
            var server = new StatusServer(identity, IPAddress.Loopback, 0, null, collect);
            server.Activity += delegate(string code)
            {
                if (code == "COLLECT_FAILED") Interlocked.Increment(ref collectFailed);
                if (code == "CLIENT_REJECTED") Interlocked.Increment(ref rejected);
                if (code == "STOPPED") Interlocked.Increment(ref stopped);
            };
            try
            {
                server.Start();
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, server.Port));
                try
                {
                    StatusClient.QueryAsync(endpoint, CancellationToken.None, true).GetAwaiter().GetResult();
                    throw new InvalidOperationException("A failed PowerSI collection returned a report.");
                }
                catch (IOException) { }
                catch (TimeoutException) { }
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref rejected) == 1, 2000) ||
                    Volatile.Read(ref collectFailed) != 1 || Volatile.Read(ref stopped) != 0 ||
                    server.Completion.IsCompleted)
                    throw new InvalidOperationException("A failed PowerSI collection stopped the status server.");
                // The plain request never reaches the callback; success proves the accept loop is still serving.
                StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult().Validate();
                if (Volatile.Read(ref calls) != 1 || Volatile.Read(ref stopped) != 0)
                    throw new InvalidOperationException("The accept loop did not survive a failed PowerSI collection.");
            }
            finally
            {
                server.Dispose();
                if (!server.Completion.Wait(2000))
                    throw new InvalidOperationException("Collection-failure status server did not stop promptly.");
            }
        }

        // An unattended Slave keeps serving the same port after a failed capture and after its listener was lost.
        private static void TestListenerRecovery(SlaveIdentity identity)
        {
            int listening = 0, retries = 0, responseFailed = 0, stopped = 0;
            var server = new StatusServer(identity, IPAddress.Loopback, 0);
            server.Activity += delegate(string code)
            {
                if (code == "LISTENING") Interlocked.Increment(ref listening);
                if (code == "LISTENER_RETRY") Interlocked.Increment(ref retries);
                if (code == "RESPONSE_FAILED") Interlocked.Increment(ref responseFailed);
                if (code == "STOPPED") Interlocked.Increment(ref stopped);
            };
            try
            {
                server.Start();
                int port = server.Port;
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, port));
                Func<MachineStatus> capture = server.CaptureStatus;
                server.CaptureStatus = delegate { throw new InvalidOperationException("capture boom"); };
                ExpectFailure<IOException>(() => StatusClient.QueryAsync(endpoint, CancellationToken.None),
                    "A failed capture returned a status.");
                server.CaptureStatus = capture;
                StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult().Validate();
                if (Volatile.Read(ref responseFailed) != 1)
                    throw new InvalidOperationException("A failed capture was not reported.");

                server.FailListenerForTest();
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref listening) == 2, 10000) ||
                    Volatile.Read(ref retries) != 1 || server.Port != port)
                    throw new InvalidOperationException("A lost listener was not opened again on its port.");
                StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult().Validate();
                if (Volatile.Read(ref stopped) != 0)
                    throw new InvalidOperationException("Listener recovery looked like a stop.");

                server.FailListenerForTest();
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref retries) == 2, 5000))
                    throw new InvalidOperationException("The second listener failure was not noticed.");
            }
            finally
            {
                server.Dispose(); // Also while it waits to open the listener again.
                if (!server.Completion.Wait(2000))
                    throw new InvalidOperationException("Recovering status server did not stop promptly.");
            }
        }

        // A Master that gave up must not keep the single client slot until the 100-second collection ends.
        private static void TestMasterDisconnect(SlaveIdentity identity)
        {
            int entered = 0, cancelled = 0;
            Func<ProcessInventory, CancellationToken, Task<PowerSiReport>> collect = async delegate(
                ProcessInventory inventory, CancellationToken cancellation)
            {
                Interlocked.Increment(ref entered);
                try { await Task.Delay(Timeout.Infinite, cancellation).ConfigureAwait(false); }
                catch (OperationCanceledException) { Interlocked.Increment(ref cancelled); throw; }
                return null;
            };
            var server = new StatusServer(identity, IPAddress.Loopback, 0, null, collect);
            try
            {
                server.Start();
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, server.Port));
                using (var cancellation = new CancellationTokenSource())
                {
                    Task<MachineStatus> query = StatusClient.QueryAsync(endpoint, cancellation.Token, true);
                    if (!SpinWait.SpinUntil(() => Volatile.Read(ref entered) == 1, 8000) ||
                        SpinWait.SpinUntil(() => Volatile.Read(ref cancelled) != 0, 2500))
                        throw new InvalidOperationException("A waiting Master did not keep its collection running.");
                    cancellation.Cancel();
                    ExpectFailure<OperationCanceledException>(() => query, "A cancelled query returned a report.");
                }
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref cancelled) == 1, 4000))
                    throw new InvalidOperationException("A disconnected Master kept the collection running.");
                StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult().Validate();
            }
            finally
            {
                server.Dispose();
                if (!server.Completion.Wait(2000))
                    throw new InvalidOperationException("Disconnect status server did not stop promptly.");
            }
        }

        private static void TestActiveCancellation(SlaveIdentity identity)
        {
            var stalled = new TcpListener(IPAddress.Loopback, 0);
            TcpClient accepted = null;
            stalled.Start();
            Task<TcpClient> acceptTask = stalled.AcceptTcpClientAsync();
            try
            {
                int port = ((IPEndPoint)stalled.LocalEndpoint).Port;
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, port));
                var stopwatch = Stopwatch.StartNew();
                using (var cancellation = new CancellationTokenSource(100))
                {
                    try
                    {
                        StatusClient.QueryAsync(endpoint, cancellation.Token).GetAwaiter().GetResult();
                        throw new InvalidOperationException("Canceled status query completed.");
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }
                stopwatch.Stop();
                if (stopwatch.ElapsedMilliseconds > 2500)
                    throw new InvalidOperationException("Status query cancellation was not prompt.");
                if (acceptTask.Status == TaskStatus.RanToCompletion) accepted = acceptTask.Result;
            }
            finally
            {
                if (accepted != null) accepted.Close();
                stalled.Stop();
            }
        }

        private static void TestLargeReportTls(SlaveIdentity identity)
        {
            DateTime captured = DateTime.UtcNow;
            string output = string.Concat(Enumerable.Repeat("PowerSI 한글 😀\r\ncontrol:\0\u0001\tend\r\n", 40000));
            string ocr = string.Concat(Enumerable.Repeat("OCR 보조 😀\n", 4000));
            var report = new PowerSiReport
            {
                CapturedUtc = captured, SessionId = 17,
                Targets = new[] { new PowerSiTargetReport
                {
                    Pid = 1701, StartUtcTicks = captured.AddHours(-1).Ticks, ProcessName = "PowerSI TLS 한글",
                    CapturedUtc = captured, State = "READ", Source = "BUFFER", Code = "BUFFER_READ",
                    BufferCode = "BUFFER_READ", VisionCode = "OUTPUT_READ", OutputText = output,
                    OcrCapturedUtc = captured.AddSeconds(1), OcrText = ocr
                } }
            };
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Task server = Task.Run(async delegate
            {
                using (TcpClient accepted = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                using (var secure = new SslStream(accepted.GetStream(), false))
                {
                    await secure.AuthenticateAsServerAsync(identity.Certificate, false, SslProtocols.Tls12, false)
                        .ConfigureAwait(false);
                    await report.WriteFramedAsync(secure, CancellationToken.None).ConfigureAwait(false);
                }
            });
            try
            {
                using (var client = new TcpClient(AddressFamily.InterNetwork))
                {
                    client.Connect(IPAddress.Loopback, ((IPEndPoint)listener.LocalEndpoint).Port);
                    RemoteCertificateValidationCallback validate = delegate(object sender, X509Certificate certificate,
                        X509Chain chain, SslPolicyErrors errors)
                    {
                        return certificate != null && LinkProtocol.ComputePin(certificate.GetRawCertData()) == identity.Pin;
                    };
                    using (var secure = new SslStream(client.GetStream(), false, validate))
                    {
                        secure.AuthenticateAsClient("RemoteMonitorLink", null, SslProtocols.Tls12, false);
                        PowerSiReport received = PowerSiReport.ReadFramedAsync(
                            new LinkProtocol.LineReader(secure), CancellationToken.None).GetAwaiter().GetResult();
                        if (received.Targets.Length != 1 || received.Targets[0].OutputText != output ||
                            received.Targets[0].OcrText != ocr || received.Targets[0].ProcessName != "PowerSI TLS 한글")
                            throw new InvalidOperationException("Large Unicode PS4 report did not round-trip over pinned TLS.");
                    }
                }
                server.GetAwaiter().GetResult();
            }
            finally
            {
                listener.Stop();
                if (!server.IsCompleted) server.Wait(2000);
            }
        }

        private static void TestDeadline(SlaveIdentity identity)
        {
            var stalled = new TcpListener(IPAddress.Loopback, 0);
            TcpClient accepted = null;
            stalled.Start();
            Task<TcpClient> acceptTask = stalled.AcceptTcpClientAsync();
            var stopwatch = Stopwatch.StartNew();
            try
            {
                int port = ((IPEndPoint)stalled.LocalEndpoint).Port;
                SlaveEndpoint endpoint = SlaveEndpoint.Parse(identity.CreatePairing(IPAddress.Loopback, port));
                try
                {
                    StatusClient.QueryAsync(endpoint, CancellationToken.None).GetAwaiter().GetResult();
                    throw new InvalidOperationException("Timed status query completed.");
                }
                catch (TimeoutException)
                {
                }
                stopwatch.Stop();
                if (stopwatch.ElapsedMilliseconds < 7000 || stopwatch.ElapsedMilliseconds > 11000)
                    throw new InvalidOperationException("Status query deadline was not bounded.");
                if (acceptTask.Status == TaskStatus.RanToCompletion) accepted = acceptTask.Result;
            }
            finally
            {
                if (accepted != null) accepted.Close();
                stalled.Stop();
            }
        }

        internal static void TestMalformedParsing()
        {
            const string pin = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
            const string token = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";
            string valid = LinkProtocol.CreatePairing(IPAddress.Loopback, 443, pin, token);
            SlaveEndpoint immutable = SlaveEndpoint.Parse(valid);
#pragma warning disable 618
            IPAddress returnedAddress = immutable.Address;
            returnedAddress.Address = IPAddress.Parse("10.0.0.1").Address;
#pragma warning restore 618
            if (!immutable.Address.Equals(IPAddress.Loopback))
                throw new InvalidOperationException("Approved endpoint address was mutable.");
            foreach (string invalid in new[]
            {
                null, string.Empty, valid + "|extra", valid + "\n", valid.Replace("127.0.0.1", "localhost"),
                valid.Replace("127.0.0.1", "127.1"), valid.Replace("|443|", "|0|"),
                valid.Replace(pin, pin.Substring(1)), valid.Replace(token, token.Substring(1)), new string('X', 161)
            })
                ExpectParseFailure(() => SlaveEndpoint.Parse(invalid));

            byte[] decoded;
            bool powerSiOnly;
            if (!LinkProtocol.TryParseRequest(LinkProtocol.CreateRequest(token), out decoded, out powerSiOnly) || powerSiOnly)
                throw new InvalidOperationException("STATUS request did not round-trip.");
            Array.Clear(decoded, 0, decoded.Length);
            if (!LinkProtocol.TryParseRequest(LinkProtocol.CreateRequest(token), out decoded))
                throw new InvalidOperationException("Legacy STATUS request parser failed.");
            Array.Clear(decoded, 0, decoded.Length);

            string powerSiRequest = LinkProtocol.CreateRequest(token, true);
            if (!LinkProtocol.TryParseRequest(powerSiRequest, out decoded, out powerSiOnly) || !powerSiOnly)
                throw new InvalidOperationException("PWRSI request did not round-trip.");
            Array.Clear(decoded, 0, decoded.Length);
            if (LinkProtocol.TryParseRequest(powerSiRequest, out decoded) || decoded != null ||
                LinkProtocol.TryParseRequest("RMS1|OTHER|" + token, out decoded, out powerSiOnly) || decoded != null)
                throw new InvalidOperationException("Unknown or wrong request operation was accepted.");

            MachineStatus sample = new MachineStatus
            {
                LocalTime = new DateTime(2026, 9, 10, 12, 34, 56),
                UptimeMinutes = 72001,
                AvailableMiB = 4096,
                TotalMiB = 8192,
                Version = LinkVersion.Value,
                Processes = new ProcessInventory()
            };
            string response = LinkProtocol.FormatStatus(sample);
            MachineStatus parsedStatus = LinkProtocol.ParseStatus(response);
            parsedStatus.Validate();
            if (parsedStatus.PowerSiOnly || parsedStatus.PowerSi != null || parsedStatus.PowerSiReport != null)
                throw new InvalidOperationException("STATUS response scope was invalid.");
            ExpectParseFailure(() => LinkProtocol.FormatStatus(sample, true));
            sample.PowerSi = PowerSiObservation.Parse("PS1:OK:RESUMED:38.000_MHZ:1:SIMULATION:38.000_MHZ:1:1");
            string powerSiResponse = LinkProtocol.FormatStatus(sample, true);
            MachineStatus parsedPowerSi = LinkProtocol.ParseStatus(powerSiResponse, true);
            parsedPowerSi.Validate();
            if (!parsedPowerSi.PowerSiOnly || parsedPowerSi.PowerSi.Serialize() != sample.PowerSi.Serialize())
                throw new InvalidOperationException("PWRSI observation did not round-trip.");
            sample.PowerSi = null;
            sample.PowerSiReport = new PowerSiReport
            {
                CapturedUtc = new DateTime(2026, 9, 10, 3, 34, 56, DateTimeKind.Utc),
                SessionId = sample.Processes.SessionId
            };
            string reportResponse = LinkProtocol.FormatStatus(sample, true);
            MachineStatus parsedReport = LinkProtocol.ParseStatus(reportResponse, true);
            if (!parsedReport.PowerSiOnly || parsedReport.PowerSi != null || parsedReport.PowerSiReport != null ||
                !LinkProtocol.IsFramedPowerSiStatus(reportResponse))
                throw new InvalidOperationException("PWRSI PS4 report header did not round-trip.");

            long processStart = new DateTime(2026, 9, 9, 12, 0, 0, DateTimeKind.Utc).Ticks;
            var identityStatus = new MachineStatus
            {
                LocalTime = sample.LocalTime,
                UptimeMinutes = sample.UptimeMinutes,
                AvailableMiB = sample.AvailableMiB,
                TotalMiB = sample.TotalMiB,
                Version = sample.Version,
                Processes = new ProcessInventory
                {
                    SessionId = 7,
                    Items = new[] { new ProcessState
                        { Pid = 71, Name = "powersi", FullName = "PowerSI", StartUtcTicks = processStart } }
                },
                PowerSiReport = new PowerSiReport
                {
                    CapturedUtc = sample.PowerSiReport.CapturedUtc,
                    SessionId = 7,
                    Targets = new[] { new PowerSiTargetReport
                    {
                        Pid = 71,
                        StartUtcTicks = processStart,
                        ProcessName = "PowerSI",
                        State = "NOT_ATTEMPTED",
                        Source = "NONE",
                        Code = "NOT_ATTEMPTED"
                    } }
                }
            };
            string identityResponse = LinkProtocol.FormatStatus(identityStatus, true);
            if (!LinkProtocol.IsFramedPowerSiStatus(identityResponse) ||
                LinkProtocol.ParseStatus(identityResponse, true).Processes.Items[0].Pid != 71)
                throw new InvalidOperationException("PWRSI target identity did not round-trip.");
            identityStatus.PowerSiReport.Targets[0].Pid = 72;
            ExpectParseFailure(() => LinkProtocol.FormatStatus(identityStatus, true));
            identityStatus.PowerSiReport.Targets[0].Pid = 71;
            identityStatus.PowerSiReport.Targets[0].StartUtcTicks = processStart + 1;
            ExpectParseFailure(() => LinkProtocol.FormatStatus(identityStatus, true));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(response, true));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(powerSiResponse));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(reportResponse));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(
                powerSiResponse.Replace("|PWRSI|", "|OTHER|"), true));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(powerSiResponse.Substring(0, powerSiResponse.LastIndexOf('|')), true));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(powerSiResponse + "|extra", true));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(powerSiResponse.Replace("PS1:OK", "PS1:EXECUTE"), true));
            ExpectParseFailure(() => LinkProtocol.ParseStatus(reportResponse.Replace("|PS4", "|PS3:legacy"), true));

            var unrelated = new MachineStatus
            {
                LocalTime = sample.LocalTime,
                UptimeMinutes = sample.UptimeMinutes,
                AvailableMiB = sample.AvailableMiB,
                TotalMiB = sample.TotalMiB,
                Version = sample.Version,
                Processes = new ProcessInventory
                {
                    SessionId = 1,
                    Items = new[] { new ProcessState { Pid = 1, Name = "worker" } }
                }
            };
            ExpectParseFailure(() => LinkProtocol.FormatStatus(unrelated, true));
            string forgedPowerSi = LinkProtocol.FormatStatus(unrelated).Replace("|STATUS|", "|PWRSI|");
            ExpectParseFailure(() => LinkProtocol.ParseStatus(forgedPowerSi, true));
            foreach (string invalid in new[]
            {
                null, response + "\n", response + "|extra", response.Replace("4096|8192", "8193|8192"),
                response.Replace("2026-09-10", "2026-99-10"), response.Replace("|72001|", "|-1|"),
                new string('X', LinkProtocol.MaxResponseLength + 1),
                response.Substring(0, response.LastIndexOf('|'))
            })
                ExpectParseFailure(() => LinkProtocol.ParseStatus(invalid));

            try
            {
                LinkProtocol.ParseStatus(response.Replace("|" + LinkVersion.Value + "|", "|0.1.58|"));
                throw new InvalidOperationException("Protocol version mismatch was accepted.");
            }
            catch (LinkVersionMismatchException mismatch)
            {
                if (mismatch.ActualVersion != "0.1.58" || !mismatch.Message.Contains(LinkVersion.Value))
                    throw new InvalidOperationException("Protocol version mismatch was not identifiable.");
            }
        }

        private static void ExpectFailure<TException>(Func<Task<MachineStatus>> action, string message)
            where TException : Exception
        {
            try
            {
                action().GetAwaiter().GetResult();
            }
            catch (TException)
            {
                return;
            }
            throw new InvalidOperationException(message);
        }

        private static void ExpectParseFailure(Action action)
        {
            try
            {
                action();
            }
            catch (FormatException)
            {
                return;
            }
            catch (InvalidDataException)
            {
                return;
            }
            throw new InvalidOperationException("Malformed protocol input was accepted.");
        }
    }
}
