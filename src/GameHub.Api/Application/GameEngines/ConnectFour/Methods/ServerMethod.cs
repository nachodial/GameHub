using System;

namespace GameHub.Application.GameEngines.ConnectFour.Methods;

public sealed class ServerMethod
{
    public static readonly ServerMethod PlacePiece = new("PlacePiece");

    private ServerMethod(string value) => Value = value;
    public string Value { get; }

    public override string ToString() => Value;
}
