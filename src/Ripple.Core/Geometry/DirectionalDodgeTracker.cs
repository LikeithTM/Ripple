namespace Ripple.Core.Geometry;

/// <summary>
/// Tracks cursor approach direction around the notch / floating island so approaching from
/// the left, right, or top (in Floating Island mode) makes the island dodge out of the way
/// to reveal underlying content, while approaching from below expands it normally.
/// </summary>
public sealed class DirectionalDodgeTracker
{
    private enum ApproachZone
    {
        None = 0,
        Below = 1,
        Side = 2,
        Top = 3
    }

    private const double HitPaddingPx = 2.0;
    private const double SideApproachMarginPx = 30.0;
    private const double LatchedClearMarginPx = 34.0;
    private const double LatchedBottomClearPx = 12.0;

    private Point2D? _lastPointer;
    private ApproachZone _lastOutsideZone;
    private bool _isDodging;
    private bool _enteredFromBelow;
    private Rect2D _latchedPillRect;

    public bool IsDodging => _isDodging;

    public bool Update(
        Point2D pointer,
        Rect2D pillRect,
        bool isFloatingIsland,
        bool isOpenOrPinned,
        bool dodgeEnabled)
    {
        if (!dodgeEnabled || isOpenOrPinned)
        {
            _isDodging = false;
            _enteredFromBelow = false;
            _lastOutsideZone = ApproachZone.None;
            _lastPointer = pointer;
            return false;
        }

        if (_isDodging)
        {
            var stillBehindIsland =
                pointer.X >= _latchedPillRect.Left - LatchedClearMarginPx &&
                pointer.X <= _latchedPillRect.Right + LatchedClearMarginPx &&
                pointer.Y >= -4.0 &&
                pointer.Y <= _latchedPillRect.Bottom + LatchedBottomClearPx;

            if (!stillBehindIsland)
            {
                _isDodging = false;
                _lastOutsideZone = pointer.Y > _latchedPillRect.Bottom
                    ? ApproachZone.Below
                    : ApproachZone.None;
            }

            _lastPointer = pointer;
            return _isDodging;
        }

        var hitRect = pillRect.Inflate(HitPaddingPx);
        if (hitRect.Contains(pointer))
        {
            if (_enteredFromBelow)
            {
                _lastPointer = pointer;
                return false;
            }

            if (_lastOutsideZone == ApproachZone.Below ||
                (_lastPointer is { } prev && CrossedBottomEdge(prev, pointer, hitRect)))
            {
                _enteredFromBelow = true;
            }
            else
            {
                // Entered from left, right, or top (including fast flicks) -> dodge
                LatchDodge(pillRect);
            }
        }
        else
        {
            _enteredFromBelow = false;

            var inSideApproach =
                _lastOutsideZone != ApproachZone.Below &&
                pointer.Y <= pillRect.Bottom - 2.0 &&
                ((pointer.X >= pillRect.Left - SideApproachMarginPx && pointer.X < pillRect.Left) ||
                 (pointer.X > pillRect.Right && pointer.X <= pillRect.Right + SideApproachMarginPx));

            var inTopApproach =
                isFloatingIsland &&
                pillRect.Top > 2.0 &&
                pointer.Y < pillRect.Top &&
                pointer.X >= pillRect.Left - SideApproachMarginPx &&
                pointer.X <= pillRect.Right + SideApproachMarginPx;

            if (inSideApproach || inTopApproach)
            {
                LatchDodge(pillRect);
            }

            _lastOutsideZone = pointer.Y > pillRect.Bottom - 2.0
                ? ApproachZone.Below
                : (isFloatingIsland && pillRect.Top > 2.0 && pointer.Y < pillRect.Top
                    ? ApproachZone.Top
                    : ApproachZone.Side);
        }

        _lastPointer = pointer;
        return _isDodging;
    }

    public bool CanPeekFromBelow(Point2D pointer, Rect2D pillRect, bool dodgeEnabled) =>
        !dodgeEnabled || (!_isDodging && pointer.Y >= pillRect.Bottom - 2.0);

    private void LatchDodge(Rect2D pillRect)
    {
        _isDodging = true;
        _enteredFromBelow = false;
        _latchedPillRect = pillRect;
    }

    private static bool CrossedBottomEdge(Point2D prev, Point2D cur, Rect2D rect)
    {
        if (prev.Y <= rect.Bottom)
        {
            return false;
        }

        var dy = cur.Y - prev.Y;
        if (Math.Abs(dy) < 1e-6)
        {
            return false;
        }

        var t = (rect.Bottom - prev.Y) / dy;
        if (t < 0.0 || t > 1.0)
        {
            return false;
        }

        var crossX = prev.X + (cur.X - prev.X) * t;
        return crossX >= rect.Left - 4.0 && crossX <= rect.Right + 4.0;
    }
}
