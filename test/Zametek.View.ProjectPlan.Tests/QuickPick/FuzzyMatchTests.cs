using Shouldly;
using Xunit;

namespace Zametek.View.ProjectPlan.Tests
{
    public class FuzzyMatchTests
    {
        [Theory]
        [InlineData("", "Anything")]
        [InlineData("bcr", "Business case refresh")]
        [InlineData("CASE", "Business case refresh")]
        [InlineData("fin glob", "Global design: finance")]
        public void Score_Given_LettersInOrder_Then_TheTextMatches(string query, string text) =>
            FuzzyMatch.Score(query, text).ShouldNotBeNull();

        [Theory]
        [InlineData("rcb", "Business case refresh")]
        [InlineData("hr fin", "Global design: finance")]
        public void Score_Given_LettersMissingOrOutOfOrder_Then_TheTextDoesNotMatch(string query, string text) =>
            FuzzyMatch.Score(query, text).ShouldBeNull();

        [Fact]
        public void Score_Given_LettersAtTheStartsOfWords_Then_TheTextScoresMoreThanLettersInsideWords() =>
            FuzzyMatch.Score("bcr", "Business case refresh")!.Value.ShouldBeGreaterThan(FuzzyMatch.Score("bcr", "Abacus rollout")!.Value);
    }
}
