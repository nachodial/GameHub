using System;

namespace GameHub.Presentation.RealTime.Methods;

public sealed class ClientMethod
{
    public static readonly ClientMethod StateUpdated = new("StateUpdated");
    public static readonly ClientMethod ActionRejected = new("ActionRejected");
    public static readonly ClientMethod MatchEnded = new("MatchEnded");

    private ClientMethod(string value) => Value = value;
    public string Value { get; }

    public override string ToString() => Value;
}
