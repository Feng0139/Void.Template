using System.Data;

namespace Void.Message.Attributes;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class TransactionIsolationAttribute(IsolationLevel isolationLevel) : Attribute
{
    public IsolationLevel IsolationLevel { get; } = isolationLevel;
}
