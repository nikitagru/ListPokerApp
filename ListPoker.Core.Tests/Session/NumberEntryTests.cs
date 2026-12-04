using ListPoker.Core.Session;

namespace ListPoker.Core.Tests.Session;

public class NumberEntryTests
{
    [Theory]
    [InlineData(9, 1)]
    [InlineData(9, 9)]
    [InlineData(1, 1)]
    [InlineData(12, 0)]
    [InlineData(12, 2)]
    [InlineData(12, 9)]
    public void Unambiguous_valid_digit_commits_on_entry(int k, int digit)
    {
        var entry = new NumberEntry();

        entry.Digit(digit, k).Should().Be(new NumberEntryResult(NumberEntryOutcome.Commit, digit));
        entry.PendingValue.Should().BeNull();
    }

    [Theory]
    [InlineData(10, 0, 10)]
    [InlineData(11, 1, 11)]
    [InlineData(12, 2, 12)]
    public void One_waits_for_a_second_digit_when_two_digit_values_are_possible(int k, int digit, int value)
    {
        var entry = new NumberEntry();

        entry.Digit(1, k).Should().Be(new NumberEntryResult(NumberEntryOutcome.Wait));
        entry.PendingValue.Should().Be(1);
        entry.Digit(digit, k).Should().Be(new NumberEntryResult(NumberEntryOutcome.Commit, value));
        entry.PendingValue.Should().BeNull();
    }

    [Fact]
    public void Enter_commits_one_and_reports_an_empty_buffer_separately()
    {
        var entry = new NumberEntry();
        entry.Digit(1, 12);

        entry.Enter().Should().Be(new NumberEntryResult(NumberEntryOutcome.Commit, 1));
        entry.Enter().Should().Be(new NumberEntryResult(NumberEntryOutcome.NoInput));
        entry.PendingValue.Should().BeNull();
    }

    [Theory]
    [InlineData(12, 3)]
    [InlineData(10, 1)]
    public void Rejecting_two_digit_input_clears_the_buffer_for_retry(int k, int nextDigit)
    {
        var entry = new NumberEntry();
        entry.Digit(1, k);

        entry.Digit(nextDigit, k).Should().Be(new NumberEntryResult(NumberEntryOutcome.Reject));
        entry.PendingValue.Should().BeNull();
        entry.Digit(2, k).Should().Be(new NumberEntryResult(NumberEntryOutcome.Commit, 2));
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(9, -1)]
    [InlineData(12, 10)]
    public void Rejects_numbers_outside_the_range_and_invalid_digits(int k, int digit)
    {
        var entry = new NumberEntry();

        entry.Digit(digit, k).Should().Be(new NumberEntryResult(NumberEntryOutcome.Reject));
        entry.PendingValue.Should().BeNull();
    }

    [Fact]
    public void Backspace_and_escape_remove_pending_digit()
    {
        var entry = new NumberEntry();
        entry.Backspace().Should().BeFalse();

        entry.Digit(1, 12);
        entry.Backspace().Should().BeTrue();
        entry.Enter().Outcome.Should().Be(NumberEntryOutcome.NoInput);

        entry.Digit(1, 12);
        entry.Reset();
        entry.PendingValue.Should().BeNull();
        entry.Enter().Outcome.Should().Be(NumberEntryOutcome.NoInput);
    }
}
