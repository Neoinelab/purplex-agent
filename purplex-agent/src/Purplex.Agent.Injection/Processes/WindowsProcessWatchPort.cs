using System.Globalization;
using System.Runtime.InteropServices;
using Purplex.Agent.Core.Probing;

namespace Purplex.Agent.Injection.Processes;

/// <summary>Windows에 있는 WMI 자동화 개체로 생성 알림을 읽는다. 별도 패키지를 필요로 하지 않는다.</summary>
public sealed class WindowsProcessWatchPort : IProcessWatchPort
{
    public IProcessWatchSubscription Open() => new WmiSubscription();

    private sealed class WmiSubscription : IProcessWatchSubscription
    {
        private object? _locator;
        private object? _connection;
        private object? _events;

        public WmiSubscription()
        {
            try
            {
                var type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator", throwOnError: true)!;
                _locator = Activator.CreateInstance(type)!;
                _connection = ((dynamic)_locator).ConnectServer(".", @"root\cimv2");
                _events = ((dynamic)_connection).ExecNotificationQuery(
                    "SELECT * FROM __InstanceCreationEvent WITHIN 2 WHERE TargetInstance ISA 'Win32_Process'", "WQL", 0x30);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public ProcessEntry? Receive(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            object? notification = null;
            var owned = new List<object>();
            var stage = "이벤트 대기";
            try
            {
                notification = ((dynamic)_events!).NextEvent(1000);
                if (notification is null)
                {
                    return null;
                }

                owned.Add(notification);
                stage = "대상 정보";
                var process = ReadValue(notification, "TargetInstance", owned);
                if (process is null)
                {
                    return null;
                }

                owned.Add(process);
                stage = "프로세스 번호";
                var raw = Convert.ToString(ReadValue(process, "ProcessId", owned), CultureInfo.InvariantCulture);
                stage = "프로세스 이름";
                var name = Convert.ToString(ReadValue(process, "Name", owned), CultureInfo.InvariantCulture) ?? string.Empty;
                return int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
                    ? new ProcessEntry(id, name) : null;
            }
            catch (COMException exception) when (notification is null && exception.ErrorCode == unchecked((int)0x80043001))
            {
                return null;
            }
            catch (COMException exception)
            {
                if (notification is not null)
                {
                    throw new ProcessNotificationReadException(stage, exception.ErrorCode);
                }

                exception.Data["WmiReadStage"] = stage;
                throw;
            }
            finally
            {
                for (var index = owned.Count - 1; index >= 0; index--)
                {
                    Release(owned[index]);
                }
            }
        }

        private static object? ReadValue(object owner, string name, List<object> owned)
        {
            object properties = ((dynamic)owner).Properties_;
            owned.Add(properties);
            object property = ((dynamic)properties).Item(name, 0);
            owned.Add(property);
            return ((dynamic)property).Value;
        }

        public void Dispose()
        {
            Release(_events);
            Release(_connection);
            Release(_locator);
            _events = null;
            _connection = null;
            _locator = null;
        }

        private static void Release(object? value)
        {
            try
            {
                if (value is not null && Marshal.IsComObject(value))
                {
                    Marshal.ReleaseComObject(value);
                }
            }
            catch (COMException exception)
            {
                exception.Data["WmiReadStage"] = "개체 해제";
                throw;
            }
        }
    }
}
