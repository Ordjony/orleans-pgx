using System.Text.Json.Serialization;

namespace Ordjony.Orleans.Pgx.Storage.Tests;

public enum Color
{
    Red,
    Green
}

public sealed class CounterState
{
    public int Count { get; set; }

    public string DisplayName { get; set; } = "";

    public Color Color { get; set; }
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(Dog), "dog")]
[JsonDerivedType(typeof(Cat), "cat")]
public class Animal
{
    public string Name { get; set; } = "";
}

public sealed class Dog : Animal
{
    public bool IsGoodBoy { get; set; }
}

public sealed class Cat : Animal
{
    public int Lives { get; set; }
}
