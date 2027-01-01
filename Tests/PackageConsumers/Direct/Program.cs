using FluentAssertions;
using Intellenum;

// The generated JSON converters would require an extra package on .NET Framework
[assembly: IntellenumDefaults(conversions: Conversions.None)]

// Throws if the package did not register itself
new { State = OrderState.Shipped }.Should().BeEquivalentTo(new { State = ShipmentState.Sent });

[Intellenum]
[Member("Shipped", 2)]
public partial class OrderState;

[Intellenum]
[Member("Sent", 2)]
public partial class ShipmentState;
