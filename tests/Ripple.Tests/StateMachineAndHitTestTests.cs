using Ripple.Core.Geometry;
using Ripple.Core.StateMachine;
using Xunit;

namespace Ripple.Tests;

internal sealed class FakeClock : ITimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 11, 14, 12, 0, 0, TimeSpan.Zero);
    public void AdvanceMs(double ms) => UtcNow = UtcNow.AddMilliseconds(ms);
}

public sealed class StateMachineAndHitTestTests
{
    [Fact]
    public void HoverIntentAndCollapseGraceDelays_PreventFlicker()
    {
        var clock = new FakeClock();
        var sm = new NotchStateMachine(new NotchStateTimingConfig(HoverIntentDelayMs: 80, CollapseGraceDelayMs: 250), clock);

        // Pointer enters: first peeks, does not expand before 80ms
        sm.UpdatePointer(true, true, new Point2D(370, 16));
        Assert.Equal(NotchState.Peek, sm.CurrentState);

        clock.AdvanceMs(50);
        sm.UpdatePointer(true, true, new Point2D(370, 16));
        Assert.Equal(NotchState.Peek, sm.CurrentState);

        // Past 80ms -> expands smoothly
        clock.AdvanceMs(40);
        sm.UpdatePointer(true, true, new Point2D(370, 16));
        Assert.Equal(NotchState.Expanded, sm.CurrentState);

        // Cursor wanders briefly outside for 150ms -> remains Expanded due to 250ms grace delay
        sm.UpdatePointer(false, true, new Point2D(370, 260));
        clock.AdvanceMs(150);
        sm.Tick();
        Assert.Equal(NotchState.Expanded, sm.CurrentState);

        // Cursor returns before grace expires -> stays Expanded cleanly
        sm.UpdatePointer(true, true, new Point2D(370, 200));
        clock.AdvanceMs(200);
        sm.Tick();
        Assert.Equal(NotchState.Expanded, sm.CurrentState);

        // Cursor leaves permanently past 250ms -> collapses cleanly
        sm.UpdatePointer(false, false, new Point2D(370, 400));
        clock.AdvanceMs(260);
        sm.Tick();
        Assert.Equal(NotchState.Rest, sm.CurrentState);
    }

    [Fact]
    public void SafeCorridorHitTester_AllowsDiagonalCursorMoveTowardExpandedCorners()
    {
        var rest = new Rect2D(280, 0, 180, 32);
        var current = new Rect2D(230, 0, 280, 110);
        var expanded = new Rect2D(140, 0, 460, 220);
        var entry = new Point2D(370, 14);

        // Cursor sweeps diagonally toward bottom-left corner (x=185, y=140) while shell is mid-morph
        var diagPoint = new Point2D(185, 140);
        var inside = SafeCorridorHitTester.IsInsideInteractiveZone(
            diagPoint, rest, current, expanded, isOpenOrOpening: true, entryPoint: entry);

        Assert.True(inside);
    }

    [Fact]
    public void FullscreenAndCollisionDodge_OverrideAndRestoreState()
    {
        var clock = new FakeClock();
        var sm = new NotchStateMachine(new NotchStateTimingConfig(), clock);

        sm.SetCollisionState(true);
        Assert.Equal(NotchState.Dodging, sm.CurrentState);

        sm.SetCollisionState(false);
        clock.AdvanceMs(200);
        sm.Tick();
        Assert.Equal(NotchState.Rest, sm.CurrentState);

        sm.SetFullscreenState(true);
        Assert.Equal(NotchState.HiddenFullscreen, sm.CurrentState);

        sm.SetFullscreenState(false);
        Assert.Equal(NotchState.Rest, sm.CurrentState);
    }

    [Fact]
    public void LiveActivity_AutoExpiresBackToRest()
    {
        var clock = new FakeClock();
        var sm = new NotchStateMachine(new NotchStateTimingConfig(), clock);

        sm.ShowLiveActivity("track-1", durationMs: 3000);
        Assert.Equal(NotchState.Activity, sm.CurrentState);

        clock.AdvanceMs(2500);
        sm.Tick();
        Assert.Equal(NotchState.Activity, sm.CurrentState);

        clock.AdvanceMs(600);
        sm.Tick();
        Assert.Equal(NotchState.Rest, sm.CurrentState);
    }

    [Fact]
    public void DirectionalDodge_DodgesOnSideAndTopApproach_AndStaysDodgedOverContent()
    {
        var pill = new Rect2D(186, 10, 188, 32);

        // Left side approach triggers dodge and stays dodged while crossing behind the island
        var leftTracker = new DirectionalDodgeTracker();
        Assert.True(leftTracker.Update(new Point2D(170, 24), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.True(leftTracker.Update(new Point2D(260, 24), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.False(leftTracker.CanPeekFromBelow(new Point2D(260, 24), pill, dodgeEnabled: true));
        // Releases once cursor leaves the behind-island area
        Assert.False(leftTracker.Update(new Point2D(260, 90), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));

        // Right side approach triggers dodge
        var rightTracker = new DirectionalDodgeTracker();
        Assert.True(rightTracker.Update(new Point2D(390, 26), pill, isFloatingIsland: false, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.True(rightTracker.Update(new Point2D(300, 26), pill, isFloatingIsland: false, isOpenOrPinned: false, dodgeEnabled: true));

        // Top approach triggers dodge in Floating Island mode
        var topTracker = new DirectionalDodgeTracker();
        Assert.True(topTracker.Update(new Point2D(280, 4), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.True(topTracker.Update(new Point2D(280, 24), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.False(topTracker.Update(new Point2D(280, 100), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
    }

    [Fact]
    public void DirectionalDodge_OpensNormallyOnlyWhenApproachingFromBelow()
    {
        var pill = new Rect2D(186, 10, 188, 32);
        var tracker = new DirectionalDodgeTracker();

        // Start below the island, then move upward across the bottom edge
        Assert.False(tracker.Update(new Point2D(280, 90), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.True(tracker.CanPeekFromBelow(new Point2D(280, 60), pill, dodgeEnabled: true));
        Assert.False(tracker.Update(new Point2D(280, 26), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.False(tracker.Update(new Point2D(280, 18), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));

        // Diagonal upward entry from below also opens normally
        var diagTracker = new DirectionalDodgeTracker();
        Assert.False(diagTracker.Update(new Point2D(220, 80), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));
        Assert.False(diagTracker.Update(new Point2D(250, 30), pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true));

        // Slow step-by-step upward approach through the 2 px bottom padding zone must never dodge and must expand cleanly
        var clock = new FakeClock();
        var sm = new NotchStateMachine(new NotchStateTimingConfig(HoverIntentDelayMs: 80, CollapseGraceDelayMs: 250), clock);
        var slowTracker = new DirectionalDodgeTracker();
        double[] ys = [60, 45, 43.5, 42.5, 41, 28, 14];
        foreach (var y in ys)
        {
            var pt = new Point2D(280, y);
            var dodge = slowTracker.Update(pt, pill, isFloatingIsland: true, isOpenOrPinned: false, dodgeEnabled: true);
            Assert.False(dodge);
            sm.SetCollisionState(dodge);
            var hit = pill.Contains(pt, padding: 2.0);
            sm.UpdatePointer(hit, slowTracker.CanPeekFromBelow(pt, pill, dodgeEnabled: true), pt);
        }

        clock.AdvanceMs(90);
        sm.Tick();
        Assert.Equal(NotchState.Expanded, sm.CurrentState);
    }

    [Fact]
    public void LiveActivity_ExpandsNormallyWithIntentDelayAndPillBounds()
    {
        var clock = new FakeClock();
        var sm = new NotchStateMachine(new NotchStateTimingConfig(HoverIntentDelayMs: 80, CollapseGraceDelayMs: 250), clock);
        var rest = new Rect2D(186, 10, 188, 32);
        var capsule = new Rect2D(130, 10, 300, 50);
        var expanded = new Rect2D(46, 10, 468, 240);

        sm.ShowLiveActivity("notif-1", durationMs: 4000);
        Assert.Equal(NotchState.Activity, sm.CurrentState);

        // Cursor inside expanded panel bounds, but outside the visible notification capsule -> must NOT expand
        var outsidePt = new Point2D(280, 120);
        var hitOutside = SafeCorridorHitTester.IsInsideInteractiveZone(outsidePt, rest, capsule, expanded, isOpenOrOpening: false);
        Assert.False(hitOutside);
        sm.UpdatePointer(hitOutside, isInsideProximityHalo: false, outsidePt);
        Assert.Equal(NotchState.Activity, sm.CurrentState);

        // Entering the notification capsule obeys HoverIntentDelayMs (does not snap open instantly)
        var insidePt = new Point2D(280, 35);
        var hitInside = SafeCorridorHitTester.IsInsideInteractiveZone(insidePt, rest, capsule, expanded, isOpenOrOpening: false);
        Assert.True(hitInside);
        sm.UpdatePointer(hitInside, isInsideProximityHalo: true, insidePt);
        Assert.Equal(NotchState.Activity, sm.CurrentState);

        clock.AdvanceMs(50);
        sm.UpdatePointer(hitInside, isInsideProximityHalo: true, insidePt);
        Assert.Equal(NotchState.Activity, sm.CurrentState);

        clock.AdvanceMs(40);
        sm.UpdatePointer(hitInside, isInsideProximityHalo: true, insidePt);
        Assert.Equal(NotchState.Expanded, sm.CurrentState);
    }
}
