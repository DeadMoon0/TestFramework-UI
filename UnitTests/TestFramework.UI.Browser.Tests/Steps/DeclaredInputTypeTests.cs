using System;
using System.Linq;
using TestFramework.Core.Steps;
using TestFramework.Core.Steps.Options;
using TestFramework.Core.Variables;
using TestFramework.UI.Browser.Scripting;
using TestFramework.UI.Browser.Steps;
using TestFramework.UI.Browser.Targeting;
using Xunit;

namespace TestFramework.UI.Browser.Tests.Steps;

/// <summary>
/// Every variable a browser step reads is declared through its reference, as the type the reference reads it as.
/// </summary>
public sealed class DeclaredInputTypeTests
{
    private static (string Key, Type? Type, bool Required)[] Declared(StepGeneric step)
    {
        StepIOContract contract = new();
        step.DeclareIO(contract);
        return [.. contract.Inputs.Select(input => (input.Key, input.DeclaredType, input.Required))];
    }

    [Fact]
    public void AFlowDeclaresItsValuesAndScriptArgumentsAsStrings()
    {
        UiBrowserFlow flow = BrowserExt.Session("shop")
            .Navigate(Var.Ref<string>("landing"))
            .Fill(Target.TestId("name"), Var.Ref<string>("customer"))
            .Execute(Js.Inline("args => args.cart").Named("cart").WithArgument("cart", Var.Ref<string>("seededCart")));

        Assert.Equal(
            [("landing", typeof(string), true), ("customer", typeof(string), true), ("seededCart", typeof(string), true)],
            Declared(flow));
    }

    [Fact]
    public void AWaitDeclaresItsPollDelayAndPatternWithTheirTypes()
    {
        StepGeneric wait = BrowserExt.Events.UrlMatches("shop", Var.Ref<string>("expectedLanding"), Var.Ref<TimeSpan>("poll"));

        Assert.Equal([("poll", typeof(TimeSpan), true), ("expectedLanding", typeof(string), true)], Declared(wait));
    }

    [Fact]
    public void AScriptWaitDeclaresItsArguments()
    {
        StepGeneric wait = BrowserExt.Events.ScriptIsTrue("shop", Js.Inline("args => args.ready").Named("ready").WithArgument("ready", Var.Ref<string>("flag")));

        Assert.Contains(("flag", typeof(string), true), Declared(wait));
    }

    [Fact]
    public void ConstantsDeclareNothing()
    {
        StepGeneric wait = BrowserExt.Events.UrlMatches("shop", Var.Const("done"), Var.Const(TimeSpan.FromSeconds(1)));

        Assert.Empty(Declared(wait));
    }
}
