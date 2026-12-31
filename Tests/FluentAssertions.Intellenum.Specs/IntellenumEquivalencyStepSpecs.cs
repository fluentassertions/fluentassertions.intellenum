using System;
using Intellenum;
using Xunit;
using Xunit.Sdk;

// The specs don't need the generated JSON converters, which would require an extra package on .NET Framework
[assembly: IntellenumDefaults(conversions: Conversions.None)]

namespace FluentAssertions.Intellenum.Specs;

public class IntellenumEquivalencyStepSpecs
{
    public class ByValue
    {
        [Fact]
        public void Members_of_different_types_with_the_same_value_are_equivalent()
        {
            // Arrange
            var subject = new { State = OrderState.Shipped };
            var expectation = new { State = ShipmentState.Sent };

            // Act / Assert
            subject.Should().BeEquivalentTo(expectation);
        }

        [Fact]
        public void Members_with_different_values_are_not_equivalent_even_if_their_names_match()
        {
            // Arrange
            var subject = new { State = OrderState.Closed };
            var expectation = new { State = ShipmentState.Closed };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, "the shipment is {0}", "done");

            // Assert
            act.Should().Throw<XunitException>().WithMessage(
                "Expected property State to equal ShipmentState.Closed {value: 4} by value " +
                "because the shipment is done, but found OrderState.Closed {value: 3}.*");
        }

        [Fact]
        public void Different_members_of_the_same_type_are_not_equivalent()
        {
            // Arrange
            var subject = new { State = OrderState.Draft };
            var expectation = new { State = OrderState.Shipped };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>()
                .WithMessage("*OrderState.Shipped {value: 2} by value, but found OrderState.Draft {value: 1}*");
        }

        [Fact]
        public void Equal_whole_numbers_of_different_types_are_equivalent()
        {
            // Arrange
            var subject = new { State = OrderState.Draft };
            var expectation = new { State = LongState.Initial };

            // Act / Assert
            subject.Should().BeEquivalentTo(expectation);
        }

        [Fact]
        public void Different_whole_numbers_of_different_types_are_not_equivalent()
        {
            // Arrange
            var subject = new { State = OrderState.Shipped };
            var expectation = new { State = LongState.Initial };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage(
                "*LongState.Initial {value: 1L} by value, but found OrderState.Shipped {value: 2}*");
        }

        [Fact]
        public void A_number_is_not_equivalent_to_a_text()
        {
            // Arrange
            var subject = new { State = OrderState.Draft };
            var expectation = new { State = TextualState.Draft };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage(
                "*TextualState.Draft {value: \"1\"} by value, but found OrderState.Draft {value: 1}*");
        }

        [Fact]
        public void A_type_marked_with_a_custom_intellenum_attribute_is_supported()
        {
            // Arrange
            var subject = new { State = OrderState.Draft };
            var expectation = new { State = CustomState.Initial };

            // Act / Assert
            subject.Should().BeEquivalentTo(expectation);
        }
    }

    public class ByName
    {
        [Fact]
        public void Members_with_the_same_name_are_equivalent_even_if_their_values_differ()
        {
            // Arrange
            var subject = new { State = OrderState.Closed };
            var expectation = new { State = ShipmentState.Closed };

            // Act / Assert
            subject.Should().BeEquivalentTo(expectation, options => options.ComparingEnumsByName());
        }

        [Fact]
        public void Members_with_different_names_are_not_equivalent_even_if_their_values_match()
        {
            // Arrange
            var subject = new { State = OrderState.Shipped };
            var expectation = new { State = ShipmentState.Sent };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, options => options.ComparingEnumsByName());

            // Assert
            act.Should().Throw<XunitException>().WithMessage(
                "*to equal ShipmentState.Sent {value: 2} by name, but found OrderState.Shipped {value: 2}*");
        }
    }

    public class CustomStrategies
    {
        [Fact]
        public void An_enum_can_be_compared_by_its_members_instead()
        {
            // Arrange
            var subject = new { State = OrderState.Shipped };
            var expectation = new { State = ShipmentState.Sent };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation,
                options => options.ComparingByMembers<ShipmentState>());

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State.Name*");
        }

        [Fact]
        public void An_enum_can_be_compared_by_its_own_equality_instead()
        {
            // Arrange
            var subject = new { State = OrderState.Shipped };
            var expectation = new { State = ShipmentState.Sent };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation,
                options => options.ComparingByValue<ShipmentState>());

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State to be Sent, but found Shipped*");
        }
    }

    public class UninitializedEnums
    {
        [Fact]
        public void An_uninitialized_subject_is_not_equivalent_to_a_member_with_the_default_value()
        {
            // Arrange
            var subject = new { State = CreateUninitialized<PaymentState>() };
            var expectation = new { State = PaymentState.Unknown };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State to be Unknown, but found *UNDEFINED*");
        }

        [Fact]
        public void A_member_with_the_default_value_is_not_equivalent_to_an_uninitialized_expectation()
        {
            // Arrange
            var subject = new { State = PaymentState.Unknown };
            var expectation = new { State = CreateUninitialized<PaymentState>() };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State to be *UNDEFINED*, but found Unknown*");
        }

        [Fact]
        public void Uninitialized_enums_of_different_types_are_not_equivalent_by_name()
        {
            // Arrange
            var subject = new { State = CreateUninitialized<PaymentState>() };
            var expectation = new { State = CreateUninitialized<OrderState>() };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation, options => options.ComparingEnumsByName());

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*UNDEFINED*UNDEFINED*");
        }

        /// <summary>
        /// Calls the default constructor like a deserializer does, because Intellenum doesn't allow calling it directly.
        /// </summary>
        private static T CreateUninitialized<T>()
            where T : new() => new();
    }

    public class ObjectGraphs
    {
        [Fact]
        public void The_root_object_can_be_an_intellenum()
        {
            // Act / Assert
            OrderState.Shipped.Should().BeEquivalentTo(ShipmentState.Sent);
        }

        [Fact]
        public void Items_in_a_collection_are_compared_regardless_of_their_order()
        {
            // Arrange
            OrderState[] subject = [OrderState.Draft, OrderState.Shipped];
            ShipmentState[] expectation = [ShipmentState.Sent, ShipmentState.Prepared];

            // Act / Assert
            subject.Should().BeEquivalentTo(expectation);
        }

        [Fact]
        public void The_failure_message_contains_the_path_to_a_nested_property()
        {
            // Arrange
            var subject = new { Order = new { State = OrderState.Draft } };
            var expectation = new { Order = new { State = ShipmentState.Sent } };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("Expected property Order.State to equal*");
        }
    }

    public class UnsupportedComparisons
    {
        [Fact]
        public void A_missing_subject_is_not_equivalent_to_a_member()
        {
            // Arrange
            var subject = new { State = (OrderState)null };
            var expectation = new { State = ShipmentState.Sent };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State*found <null>*");
        }

        [Fact]
        public void A_member_is_not_equivalent_to_a_missing_expectation()
        {
            // Arrange
            var subject = new { State = OrderState.Draft };
            var expectation = new { State = (ShipmentState)null };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State*to be <null>*");
        }

        [Fact]
        public void A_member_is_not_equivalent_to_a_regular_enum()
        {
            // Arrange
            var subject = new { State = OrderState.Draft };
            var expectation = new { State = RegularState.Draft };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State*RegularState.Draft*");
        }

        [Fact]
        public void A_regular_enum_is_not_equivalent_to_a_member()
        {
            // Arrange
            var subject = new { State = RegularState.Draft };
            var expectation = new { State = OrderState.Draft };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State*RegularState.Draft*");
        }

        [Fact]
        public void A_regular_object_that_looks_like_an_intellenum_is_compared_by_its_properties()
        {
            // Arrange
            var subject = new { State = new LookAlike(1, "Draft") };
            var expectation = new { State = new LookAlike(1, "Prepared") };

            // Act
            Action act = () => subject.Should().BeEquivalentTo(expectation);

            // Assert
            act.Should().Throw<XunitException>().WithMessage("*State.Name*");
        }
    }

    private enum RegularState
    {
        Draft = 1
    }

    private sealed class LookAlike(int value, string name)
    {
        public int Value { get; } = value;

        public string Name { get; } = name;
    }
}

[Intellenum]
[Member("Draft", 1)]
[Member("Shipped", 2)]
[Member("Closed", 3)]
public partial class OrderState;

[Intellenum<int>]
[Member("Prepared", 1)]
[Member("Sent", 2)]
[Member("Closed", 4)]
public partial class ShipmentState;

[Intellenum]
[Member("Unknown", 0)]
public partial class PaymentState;

[Intellenum<long>]
[Member("Initial", 1L)]
public partial class LongState;

[Intellenum<string>]
[Member("Draft", "1")]
public partial class TextualState;

[AttributeUsage(AttributeTargets.Class)]
public sealed class CustomIntellenumAttribute : IntellenumAttribute<int>;

[CustomIntellenum]
[Member("Initial", 1)]
public partial class CustomState;
