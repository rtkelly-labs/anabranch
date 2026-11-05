using CsCheck;
using Oxbow.Core.Stack;

namespace Oxbow.Core.Tests.Stack;

/// <summary>
/// Model-based stateful tests: random sequences of operations run against <see cref="Fork"/> and
/// <see cref="StackModel"/>, which must agree after every step. The swarm test also switches some operations off for
/// each sequence (Groce et al., "Swarm Testing", ISSTA 2012), so long runs of the remaining ones happen. The two tests
/// run the same number of sequences, so their mutation kills can be compared.
/// </summary>
[TestClass]
public sealed class StackPropertyTests
{
    [TestMethod]
    public void TheStackAgreesWithTheModel() => StackGen.Scenarios(swarm: false).Sample(Run, print: StackGen.Describe);

    [TestMethod]
    public void TheStackAgreesWithTheModelUnderSwarm() => StackGen.Scenarios(swarm: true).Sample(Run, print: StackGen.Describe);

    static void Run(Scenario scenario)
    {
        var actual = Fork.On(scenario.Upstream);
        var model = new StackModel(scenario.Upstream);
        for (var step = 0; step < scenario.Operations.Count; step++)
        {
            var operation = scenario.Operations[step];
            var at = $"step {step + 1}, {operation}";
            switch (operation)
            {
                case AddOperation add:
                    var change = add.Resolve(model);
                    actual = Agree(at, actual, actual.Add(change), model.Add(change));
                    break;
                case AddDependencyOperation addDependency:
                    var (from, to) = addDependency.Resolve(model);
                    actual = Agree(at, actual, actual.AddDependency(from, to), model.AddDependency(from, to));
                    break;
                case RemoveDependencyOperation removeDependency:
                    var (slug, dependency) = removeDependency.Resolve(model);
                    actual = Agree(at, actual, actual.RemoveDependency(slug, dependency), model.RemoveDependency(slug, dependency));
                    break;
                case RetireOperation retire:
                    var retiring = retire.Resolve(model);
                    actual = Agree(at, actual, actual.Retire(retiring), model.Retire(retiring));
                    break;
                case RebaselineOperation rebaseline:
                    var upstream = rebaseline.Resolve(model);
                    var result = actual.Rebaseline(upstream);
                    var expected = model.Rebaseline(upstream);
                    Assert.AreEqual(string.Join(", ", expected.Retired), string.Join(", ", result.Retired), $"{at}: retired");
                    Assert.AreEqual(expected.StoppedSlug, result.StoppedSlug, $"{at}: stopped on");
                    Assert.AreEqual(expected.StoppedPath, result.StoppedPath, $"{at}: stopped at");
                    Assert.AreEqual(expected.StoppedSlug is null, result.Stack is not null, $"{at}: a stack only when it did not stop");
                    actual = result.Stack ?? actual;
                    break;
                default:
                    throw new InvalidOperationException(operation.ToString());
            }
            Check(at, actual, model);
        }
    }

    static Fork Agree(string at, Fork current, StackResult actual, Refusal? expected)
    {
        Assert.AreEqual(expected?.ToString(), actual.Refusal?.ToString(), $"{at}: refusal");
        Assert.AreEqual(expected is null, actual.Stack is not null, $"{at}: a stack only when accepted");
        return actual.Stack ?? current;
    }

    static void Check(string at, Fork actual, StackModel model)
    {
        var order = actual.Order();
        Assert.AreEqual(string.Join(", ", model.Order()), string.Join(", ", order), $"{at}: order");
        Assert.AreEqual(model.Apply().ToString(), actual.Apply().ToString(), $"{at}: apply");
        Assert.AreEqual(model.Upstream, actual.Upstream, $"{at}: upstream");

        // The rules themselves, independent of the model.
        Assert.AreEqual(actual.Changes.Count, order.Length, $"{at}: every change is placed once");
        foreach (var (slug, change) in actual.Changes)
        {
            foreach (var dependency in change.DependsOn)
            {
                if (order.IndexOf(dependency) >= order.IndexOf(slug))
                {
                    Assert.Fail($"{at}: {slug} does not come after {dependency}");
                }
                if (actual.Changes[dependency].Wave > change.Wave)
                {
                    Assert.Fail($"{at}: {slug} depends on {dependency} in an outer wave");
                }
            }
        }
    }
}
