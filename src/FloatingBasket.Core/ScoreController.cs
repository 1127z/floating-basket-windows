namespace FloatingBasket.Core;

public sealed class ScoreController
{
    private bool _armed;
    private bool _enteredFromBelow;
    private bool _completed;

    public bool EvaluatePassage(
        Vec2 previous,
        Vec2 current,
        Vec2 hoopCenter,
        double halfWidth,
        double confirmationOffset = 32)
    {
        if (_completed) return false;
        var rimY = hoopCenter.Y;
        var confirmationY = hoopCenter.Y + confirmationOffset;

        if (TryCrossUpward(previous, current, confirmationY, out var upwardX) &&
            IsInside(upwardX, hoopCenter.X, halfWidth))
        {
            _enteredFromBelow = true;
            _armed = false;
        }

        if (TryCrossUpward(previous, current, rimY, out _))
            _armed = false;

        if (TryCrossDownward(previous, current, rimY, out var rimX))
        {
            _armed = !_enteredFromBelow && IsInside(rimX, hoopCenter.X, halfWidth);
        }

        if (!TryCrossDownward(previous, current, confirmationY, out var confirmationX))
            return false;

        if (_enteredFromBelow)
        {
            _enteredFromBelow = false;
            _armed = false;
            return false;
        }

        var scored = _armed && IsInside(confirmationX, hoopCenter.X, halfWidth);
        _armed = false;
        if (!scored) return false;
        _completed = true;
        return true;
    }

    public void Reset()
    {
        _armed = false;
        _enteredFromBelow = false;
        _completed = false;
    }

    private static bool TryCrossDownward(Vec2 previous, Vec2 current, double y, out double x) =>
        TryCross(previous, current, y, movingDown: true, out x);

    private static bool TryCrossUpward(Vec2 previous, Vec2 current, double y, out double x) =>
        TryCross(previous, current, y, movingDown: false, out x);

    private static bool TryCross(Vec2 previous, Vec2 current, double y, bool movingDown, out double x)
    {
        x = 0;
        var deltaY = current.Y - previous.Y;
        if (movingDown)
        {
            if (deltaY <= 0 || previous.Y >= y || current.Y < y) return false;
        }
        else
        {
            if (deltaY >= 0 || previous.Y <= y || current.Y > y) return false;
        }

        var t = (y - previous.Y) / deltaY;
        x = previous.X + (current.X - previous.X) * t;
        return true;
    }

    private static bool IsInside(double x, double centerX, double halfWidth) =>
        Math.Abs(x - centerX) <= halfWidth;
}
