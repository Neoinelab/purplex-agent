// S-31·S-32 표본: LDAP/RPC 쌍둥이(Breaking)와 짝이 아니거나 대상이 아닌 타입(Conforming).
namespace Purplex.Agent.Architecture.Tests.Samples.TwinTypes.Breaking
{
    internal sealed class LdapEventCounter
    {
        private int _count;

        public int Total => _count;

        public void Add() => _count++;

        public void Reset() => _count = 0;
    }

    internal sealed class RpcEventCounter
    {
        private int _count;

        public int Total => _count;

        public int Peak { get; private set; }

        public void Add() => Peak = Math.Max(Peak, ++_count);

        public void Reset() => _count = 0;
    }

    internal interface ILdapSink
    {
        void Write(string line);

        void Flush();
    }

    internal interface IRpcSink
    {
        void Write(string line);

        void Flush();
    }
}

namespace Purplex.Agent.Architecture.Tests.Samples.TwinTypes.Conforming
{
    internal interface IGrpcSender
    {
        void Send(string line);

        void Close();
    }

    internal interface ISender
    {
        void Send(string line);

        void Close();
    }

    internal interface ILdapReader
    {
        int A { get; }

        int B { get; }

        int C { get; }

        int D { get; }

        int E { get; }
    }

    internal interface IRpcReader
    {
        int A { get; }

        int B { get; }

        int X { get; }

        int Y { get; }

        int Z { get; }
    }

    internal sealed record class LdapAuditEntry(string Client, string Operation);

    internal sealed record class RpcAuditEntry(string Client, string Operation);

    internal enum LdapAccessMode
    {
        Read,
        Write,
    }

    internal enum RpcAccessMode
    {
        Read,
        Write,
    }

    internal static class Outer
    {
        internal interface ILdapPart
        {
            void Run();
        }

        internal interface IRpcPart
        {
            void Run();
        }
    }

    internal sealed class LdapMarker;

    internal sealed class RpcMarker;
}
