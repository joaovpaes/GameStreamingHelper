using GameStreamingHelper.Application.Controller;
using GameStreamingHelper.Application.Overlay;
using GameStreamingHelper.Domain.Session;
using GameStreamingHelper.Domain.Settings;
using Shouldly;
using Xunit;

namespace GameStreamingHelper.Application.Tests.Overlay;

/// <summary>E26: the question "Create the profile?" is already up when the overlay opens over a stream of a device without one
/// (addendum E26 of docs/adr/0023-salvar-no-perfil-pelo-overlay.md).</summary>
public class OverlayModelNewDeviceTests
{
    private static OverlayModel Model(string device = "Fire TV")
    {
        ClientProfile[] profiles = [ProfileForm.BlankForDevice("TV") with { Id = "tv" }];
        var client = new ClientRequest { Name = device };
        var model = new OverlayModel();
        model.ConfigureCloseGame();
        model.Configure(
            new ProfilesModel(profiles, client, "tv", "tv"),
            new AdjustModel(ActiveEnvironment.FromProfile(profiles[0], client), profiles, client, []));
        model.ConfigureNewProfile("tv");
        return model;
    }

    [Fact]
    public void The_question_is_the_one_of_the_profiles_tab()
    {
        var model = Model();

        model.OfferNewProfile().ShouldBeTrue();

        model.NewProfileOffered.ShouldBeTrue();
        model.Screen.ShouldBe(OverlayScreen.Home);
        model.NewProfile!.Save.Profile.Name.ShouldBe("Fire TV");
        model.NewProfile.BaseName.ShouldBe("TV");
    }

    [Theory]
    [InlineData(NavInput.Confirm, OverlayRequest.CreateProfile)]
    [InlineData(NavInput.Back, OverlayRequest.DeclineNewProfile)]
    public void A_and_B_answer_it(NavInput input, OverlayRequest expected)
    {
        var model = Model();
        model.OfferNewProfile();

        model.Handle(input).ShouldBe(expected);

        model.NewProfile.ShouldBeNull();
        model.NewProfileOffered.ShouldBeFalse();
        model.Screen.ShouldBe(OverlayScreen.Home);
    }

    [Theory]
    [InlineData(NavInput.Up)]
    [InlineData(NavInput.Down)]
    [InlineData(NavInput.NextTab)]
    [InlineData(NavInput.PrevTab)]
    public void Nothing_moves_under_it(NavInput input)
    {
        var model = Model();
        model.OfferNewProfile();
        var selected = model.Selected;

        model.Handle(input).ShouldBe(OverlayRequest.None);

        model.NewProfileOffered.ShouldBeTrue();
        model.Selected.ShouldBe(selected);
    }

    [Fact]
    public void Somebody_already_using_the_overlay_is_not_interrupted()
    {
        var model = Model();
        model.Handle(NavInput.Down);

        model.OfferNewProfile().ShouldBeFalse();

        model.NewProfile.ShouldBeNull();
    }

    [Fact]
    public void A_device_with_its_own_profile_gets_no_question()
    {
        var model = Model(device: "TV");

        model.OfferNewProfile().ShouldBeFalse();

        model.NewProfileOffered.ShouldBeFalse();
    }

    [Fact]
    public void B_on_the_question_the_person_asked_for_is_not_a_no_for_good()
    {
        var model = Model();
        OverlayTabs.Go(model, OverlayScreen.Profiles);
        model.Handle(NavInput.Down);
        model.Handle(NavInput.Confirm);
        model.NewProfile.ShouldNotBeNull();
        model.NewProfileOffered.ShouldBeFalse();

        model.Handle(NavInput.Back).ShouldBe(OverlayRequest.None);
    }

    [Fact]
    public void A_restore_takes_it_down()
    {
        var model = Model();
        model.OfferNewProfile();

        model.MarkRestored();

        model.NewProfile.ShouldBeNull();
        model.NewProfileOffered.ShouldBeFalse();
    }
}
