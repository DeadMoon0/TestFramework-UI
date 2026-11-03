using System;
using System.Threading.Tasks;
using TestFramework.Core.Timelines;
using TestFramework.UI.Browser.Exceptions;
using TestFramework.UI.Browser.Reading;
using TestFramework.UI.Browser.Targeting;
using TestFramework.UI.Browser.Tests.Shared;
using Xunit.Abstractions;

namespace TestFramework.UI.Browser.Tests.Browser;

/// <summary>
/// Reading values off the page, and choosing from list controls of both kinds.
/// </summary>
/// <remarks>
/// The checkout page carries a native <c>&lt;select&gt;</c> and a Material combobox side by side on
/// purpose: the same verbs must drive both, and the reads must answer in their own types.
/// </remarks>
[Collection(SampleAppCollection.Name)]
public class ReadingTests(SampleAppFixture fixture, ITestOutputHelper output)
{
    [BrowserFact]
    public async Task WhatAFormHoldsComesBackTyped()
    {
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/checkout")
                .Fill("Email", "showroom@example.test")
                .Check("Accept terms")
                .Choose("Shipping", "Express")                                  // native select, by LABEL - its value is 'express'
                .Choose("Country", "Austria")                                   // Material combobox, options in an overlay
                .Read(Value.FieldValue(Target.Field("Email")), "email")
                .Read(Value.Checked(Target.Checkbox("Accept terms")), "accepted")
                .Read(Value.SelectedOption(Target.Field("Shipping")), "shipping")
                .Read(Value.SelectedOption(Target.Field("Country")), "country")
                .Read(Value.Url(), "where"))
                .Label("form")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            // A field's value, not its text - the text of an input is empty however much was typed.
            run.Variable<string>("email").Should().Be("showroom@example.test");

            // A tick is a bool, not the string "true".
            run.Variable<bool>("accepted").Should().Be(true);

            // Both list controls answer with what a person sees, whichever way they are built.
            run.Variable<string>("shipping").Should().Be("Express");
            run.Variable<string>("country").Should().Be("Austria");

            run.Variable<string>("where").Should().Contain("/checkout");
        });
    }

    [BrowserFact]
    public async Task CountsAndAttributesAnswerAboutThePage()
    {
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/orders")
                .Expect("Anvil")
                .Read(Value.Count(Target.Css("app-order-row")), "rows")
                .Read(Value.Count(Target.Css("app-invoice-row")), "invoices")   // zero is an answer
                .Read(Value.Attribute(Target.Section("Orders All"), "data-count"), "declared"))
                .Label("orders")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            // The page and its own attribute agree - and the count is an int, so this comparison is numeric.
            run.Variable<int>("rows").Should().Be(2);
            run.Variable<int>("invoices").Should().Be(0);
            run.Variable<string>("declared").Should().Be("2");
        });
    }

    [BrowserFact]
    public async Task WhatTheApplicationStoresIsReadable()
    {
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/products")
                .Click("Add Anvil to cart")
                .Expect("1 item in cart")
                .Read(Value.LocalStorage("sample-app.cart"), "storedCart"))
                .Label("cart")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            // The raw stored string: whether it is JSON and what its culture is are the application's
            // business, and a test that cares parses it with a Transform of its own.
            run.Variable<string>("storedCart").Should().Contain("Anvil");
        });
    }

    [BrowserFact]
    public async Task TheQueryStringIsReadableParameterByParameter()
    {
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/confirmation?total=138&shipping=express")
                .Expect("Thank you")
                .Read(Value.QueryParam("shipping"), "shipping"))
                .Label("landed")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.Variable<string>("shipping").Should().Be("express");
        });
    }

    [BrowserFact]
    public async Task AMissingValueNamesWhatIsThereInstead()
    {
        // The reader's failure contract, once per family: the fix should be a copy, not an expedition.
        Timeline attributes = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/orders")
                .Expect("Anvil")
                .Read(Value.Attribute(Target.Section("Orders All"), "data-nope"), "x"))
                .Label("read")
            .Build();

        await attributes.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.ExpectIncomplete();
            UiActionFailedException failure = Assert.IsType<UiActionFailedException>(run.Step("read").LastResult.Exception);

            Assert.Contains("no attribute 'data-nope'", failure.Message, StringComparison.Ordinal);
            Assert.Contains("'data-count'", failure.Message, StringComparison.Ordinal);
        });

        Timeline parameters = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/confirmation?total=138")
                .Expect("Thank you")
                .Read(Value.QueryParam("nope"), "x"))
                .Label("read")
            .Build();

        await parameters.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.ExpectIncomplete();
            UiActionFailedException failure = Assert.IsType<UiActionFailedException>(run.Step("read").LastResult.Exception);

            Assert.Contains("no query parameter 'nope'", failure.Message, StringComparison.Ordinal);
            Assert.Contains("'total'", failure.Message, StringComparison.Ordinal);
        });
    }

    [BrowserFact]
    public async Task AFillThatMissesNamesTheFieldsThePageOffers()
    {
        // Regression: collecting these suggestions once built GetByPlaceholder(null) and crashed with a
        // NullReferenceException - so every transiently mis-timed Fill died on the message instead of
        // retrying, and a genuinely mistyped field name got a crash instead of the way out.
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/checkout")
                .Fill("Emial", "typo@example.test"))
                .Label("typo")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.ExpectIncomplete();
            UiActionFailedException failure = Assert.IsType<UiActionFailedException>(run.Step("typo").LastResult.Exception);

            Assert.DoesNotContain("Object reference", failure.Message, StringComparison.Ordinal);

            // The fields the page does offer, read off the role channels - including the placeholder-only
            // one, whose accessible name is its placeholder.
            Assert.Contains("Email", failure.Message, StringComparison.Ordinal);
            Assert.Contains("Street", failure.Message, StringComparison.Ordinal);

            output.WriteLine(failure.Message);
        });
    }

    [BrowserFact]
    public async Task SelectRefusesAComboboxAndNamesTheVerbThatDrivesIt()
    {
        // The most likely mistake a Material shop will make, met with the answer rather than a mystery:
        // Select is the native-only verb, and the message says what to use instead.
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/checkout")
                .Select("Country", "Austria"))
                .Label("wrong-verb")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.ExpectIncomplete();
            UiActionFailedException failure = Assert.IsType<UiActionFailedException>(run.Step("wrong-verb").LastResult.Exception);

            Assert.Contains("not a native <select>", failure.Message, StringComparison.Ordinal);
            Assert.Contains("Choose(", failure.Message, StringComparison.Ordinal);

            output.WriteLine(failure.Message);
        });
    }

    [BrowserFact]
    public async Task AnOptionNobodyOffersFailsListingTheOnesOffered()
    {
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/checkout")
                .Choose("Country", "France"))
                .Label("choose")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.ExpectIncomplete();
            UiActionFailedException failure = Assert.IsType<UiActionFailedException>(run.Step("choose").LastResult.Exception);

            Assert.Contains("no option 'France'", failure.Message, StringComparison.Ordinal);
            Assert.Contains("'Germany'", failure.Message, StringComparison.Ordinal);
            Assert.Contains("'Austria'", failure.Message, StringComparison.Ordinal);

            output.WriteLine(failure.Message);
        });
    }

    [BrowserFact]
    public async Task ACookieTheBrowserHoldsIsReadable()
    {
        // The changelog page plants one on arrival; the read asks the browser's jar, not
        // document.cookie, so an HttpOnly cookie would answer the same way.
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/scrolling")
                .Expect("The newest entry is at the top.")
                .Read(Value.Cookie("changelog-visited"), "visited"))
                .Label("read")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.Variable<string>("visited").Should().Be("yes");
        });
    }

    [BrowserFact]
    public async Task ACookieReadIntoAVariable_IsComparedButNeverQuoted()
    {
        // A cookie is typically a session token. The trace already showed a placeholder; the variable it was read
        // into still reached the debugger, the value files and a failed assertion's message in clear.
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/scrolling")
                .Expect("The newest entry is at the top.")
                .Read(Value.Cookie("changelog-visited"), "visited"))
                .Label("read")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            Assert.True(run.VariableStore.IsSecret("visited"));
            run.Variable<string>("visited").Should().Be("yes");

            TestFramework.Core.Exceptions.ValueAssertionException failure = Assert.Throws<TestFramework.Core.Exceptions.ValueAssertionException>(
                () => run.Variable<string>("visited").Should().Be("no"));
            Assert.DoesNotContain("yes", failure.Message, StringComparison.Ordinal);
        });
    }

    [BrowserFact]
    public async Task AMissingCookieNamesTheOnesTheBrowserHolds()
    {
        Timeline timeline = Timeline.Create()
            .Trigger(BrowserExt.Session("shop")
                .Navigate("/scrolling")
                .Expect("The newest entry is at the top.")
                .Read(Value.Cookie("session-token"), "x"))
                .Label("read")
            .Build();

        await timeline.SetupRun(fixture.Services(), output.WriteLine).RunAsync(run =>
        {
            run.ExpectIncomplete();
            UiActionFailedException failure = Assert.IsType<UiActionFailedException>(run.Step("read").LastResult.Exception);

            Assert.Contains("no cookie 'session-token'", failure.Message, StringComparison.Ordinal);
            Assert.Contains("'changelog-visited'", failure.Message, StringComparison.Ordinal);

            output.WriteLine(failure.Message);
        });
    }
}
