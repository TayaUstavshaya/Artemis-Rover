using System;
using System.Threading;
using Futurift.DataSenders;

namespace ArtemisRover
{
    /// <summary>
    /// Безопасная обёртка над IDataSender: исключения сокета не выходят в поток таймера
    /// (иначе игра могла бы падать при недоступной сети в лаборатории). Считает отправленные пакеты.
    /// </summary>
    public class SafeDataSender : IDataSender
    {
        private readonly IDataSender _inner;
        private int _packets;
        private int _errors;

        public SafeDataSender(IDataSender inner) { _inner = inner; }

        public bool IsConnected => _inner != null && _inner.IsConnected;
        public int PacketsSent => Volatile.Read(ref _packets);
        public int ErrorCount => Volatile.Read(ref _errors);
        public string LastError { get; private set; }

        public void SendData(byte[] data)
        {
            try
            {
                _inner.SendData(data);
                Interlocked.Increment(ref _packets);
            }
            catch (Exception e)
            {
                Interlocked.Increment(ref _errors);
                LastError = e.GetType().Name;
            }
        }

        public void Start()
        {
            try { _inner.Start(); } catch (Exception e) { LastError = e.GetType().Name; }
        }

        public void Stop()
        {
            try { _inner.Stop(); } catch (Exception e) { LastError = e.GetType().Name; }
        }
    }
}
