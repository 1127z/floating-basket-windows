using FloatingBasket.App;
using FloatingBasket.Core;

var failures = new List<string>();

Check("Forward aim launches toward pointer", () =>
{
    var velocity = ShotController.LaunchVelocity(new Vec2(100, 100), new Vec2(150, 50));
    return velocity.X > 0 && velocity.Y < 0;
});

Check("Tiny aim does not launch", () =>
    ShotController.LaunchVelocity(new Vec2(100, 100), new Vec2(105, 105)) == Vec2.Zero);

Check("Aim distance is clamped", () =>
    Math.Abs(ShotController.ClampAimVector(Vec2.Zero, new Vec2(1000, 0)).Length - GameTuning.MaximumDrag) < 0.001);

Check("Normal downward basket scores", () =>
{
    var score = new ScoreController();
    var hoop = Vec2.Zero;
    var armed = score.EvaluatePassage(new Vec2(0, -10), new Vec2(0, 10), hoop, 41);
    return !armed && score.EvaluatePassage(new Vec2(0, 10), new Vec2(0, 40), hoop, 41);
});

Check("Entry from below does not score", () =>
{
    var score = new ScoreController();
    var hoop = Vec2.Zero;
    score.EvaluatePassage(new Vec2(0, 50), new Vec2(0, 20), hoop, 41);
    score.EvaluatePassage(new Vec2(0, 20), new Vec2(0, -10), hoop, 41);
    return !score.EvaluatePassage(new Vec2(0, -10), new Vec2(0, 40), hoop, 41);
});

Check("One passage scores only once", () =>
{
    var score = new ScoreController();
    var hoop = Vec2.Zero;
    var first = score.EvaluatePassage(new Vec2(0, -10), new Vec2(0, 40), hoop, 41);
    var second = score.EvaluatePassage(new Vec2(0, -10), new Vec2(0, 40), hoop, 41);
    return first && !second;
});

Check("High-speed single-frame passage scores", () =>
{
    var score = new ScoreController();
    return score.EvaluatePassage(new Vec2(5, -20), new Vec2(5, 55), Vec2.Zero, 41);
});

Check("Rim deflection can re-enter scoring channel", () =>
{
    var score = new ScoreController();
    score.EvaluatePassage(new Vec2(90, -10), new Vec2(90, 10), Vec2.Zero, 41);
    score.EvaluatePassage(new Vec2(90, 10), new Vec2(0, -5), Vec2.Zero, 41);
    return score.EvaluatePassage(new Vec2(0, -5), new Vec2(0, 40), Vec2.Zero, 41);
});

Check("Restart restores initial state", () =>
{
    var game = new BasketballGame(1200, 800);
    game.BeginAim(game.BallPosition);
    game.ReleaseAim(game.BallPosition + new Vec2(100, -100));
    game.Restart();
    return game.State == BallState.Ready && game.Score == 0 && game.Attempts == 0;
});

Check("Long physics run remains finite", () =>
{
    var game = new BasketballGame(1200, 800);
    game.BeginAim(game.BallPosition);
    game.ReleaseAim(game.BallPosition + new Vec2(180, -120));
    for (var i = 0; i < 120 * 20; i++) game.Step(GameTuning.FixedStep);
    return double.IsFinite(game.BallPosition.X) && double.IsFinite(game.BallPosition.Y) &&
           game.NetPoints.All(point => double.IsFinite(point.X) && double.IsFinite(point.Y));
});

Check("Net remains stable under repeated contact", () =>
{
    var net = new NetSimulation();
    for (var i = 0; i < 120 * 30; i++)
        net.Step(GameTuning.FixedStep, new Vec2(-42, 35), 25, new Vec2(0, 300));
    return net.Points.All(point => double.IsFinite(point.X) && double.IsFinite(point.Y)) &&
           net.Points.Max(point => Math.Abs(point.X)) < 200 && net.Points.Max(point => Math.Abs(point.Y)) < 200;
});

Check("Rim opening has no invisible net wall", () =>
{
    var net = new NetSimulation();
    var reaction = net.Step(GameTuning.FixedStep, new Vec2(0, 24), 25, new Vec2(0, 500));
    return reaction.Length < 0.001;
});

Check("Ball passes through lower net opening", () =>
{
    var net = new NetSimulation();
    var reaction = net.Step(GameTuning.FixedStep, new Vec2(0, 70), 25, new Vec2(0, 500));
    return reaction.Length < 0.001;
});

Check("Side net still reacts to ball", () =>
{
    var net = new NetSimulation();
    var reaction = net.Step(GameTuning.FixedStep, new Vec2(-43, 35), 25, new Vec2(100, 300));
    return reaction.Length > 0.001;
});

Check("Silent 24-second violation resets", () =>
{
    var game = new BasketballGame(1200, 800);
    game.SetMode(PlayMode.ShotClock24);
    game.BeginAim(game.BallPosition);
    for (var i = 0; i < 120 * 24 + 1; i++) game.Step(GameTuning.FixedStep);
    return game.State == BallState.Ready && game.ShotClockRemaining == 24 && game.ViolationFlash > 0;
});

Check("Sensitivity changes launch speed", () =>
{
    var low = new BasketballGame(1200, 800);
    low.ApplyGameplaySettings(0.5, GravityPreset.Normal);
    low.BeginAim(low.BallPosition);
    low.ReleaseAim(low.BallPosition + new Vec2(100, -50));
    var high = new BasketballGame(1200, 800);
    high.ApplyGameplaySettings(1.5, GravityPreset.Normal);
    high.BeginAim(high.BallPosition);
    high.ReleaseAim(high.BallPosition + new Vec2(100, -50));
    return high.BallVelocity.Length > low.BallVelocity.Length;
});

Check("Invalid settings are clamped", () =>
{
    var game = new BasketballGame(1200, 800);
    game.ApplyGameplaySettings(99, (GravityPreset)99);
    return game.LaunchSensitivity == 1.5 && game.Gravity == GravityPreset.Normal;
});

Check("Legacy settings receive new defaults", () =>
{
    const string oldJson = """
        { "HoopHeightFraction": 0.42, "Mode": 0, "DisplayDeviceName": null }
        """;
    var settings = AppSettingsService.Parse(oldJson);
    return settings.LaunchSensitivity == 1 && settings.Gravity == GravityPreset.Normal && settings.ShowScoreboard;
});

Check("Near free-play shot is worth two", () =>
{
    var game = new BasketballGame(1200, 800);
    return game.ScoreValueForRelease(game.HoopCenter.X - 100) == 2;
});

Check("Distant free-play shot is worth three", () =>
{
    var game = new BasketballGame(1200, 800);
    return game.ScoreValueForRelease(20) == 3;
});

Check("Shot clock mode scores one point", () =>
{
    var game = new BasketballGame(1200, 800);
    game.SetMode(PlayMode.ShotClock24);
    return game.ScoreValueForRelease(20) == 1;
});

Check("Ball rotation remains finite", () =>
{
    var game = new BasketballGame(1200, 800);
    game.BeginAim(game.BallPosition);
    game.ReleaseAim(game.BallPosition + new Vec2(180, -100));
    for (var i = 0; i < 120 * 60; i++) game.Step(GameTuning.FixedStep);
    return double.IsFinite(game.BallRotationDegrees);
});

Check("Preview matches actual first trajectory point", () =>
{
    var game = new BasketballGame(1200, 800);
    var pointer = game.BallPosition + new Vec2(180, -150);
    game.BeginAim(game.BallPosition);
    game.UpdateAim(pointer);
    var preview = game.AimPreviewPoints[0];
    game.ReleaseAim(pointer);
    for (var i = 0; i < 6; i++) game.Step(GameTuning.FixedStep);
    return (game.BallPosition - preview).Length < 0.01;
});

Check("Default-height hoop is reachable", () =>
{
    var game = new BasketballGame(1200, 800);
    var pointer = game.BallPosition + new Vec2(180, -160);
    var preview = ShotController.PreviewTrajectory(
        game.BallPosition, pointer, 1, game.CurrentGravityAcceleration);
    return preview.Min(point => (point - game.HoopCenter).Length) < 100;
});

Check("Complete default-court shot updates score", () =>
{
    for (var angleDegrees = 45; angleDegrees <= 75; angleDegrees += 2)
    for (var aimLength = 70; aimLength <= 220; aimLength += 5)
    {
        var game = new BasketballGame(1200, 800);
        var angle = angleDegrees * Math.PI / 180;
        var pointer = game.BallPosition + new Vec2(
            Math.Cos(angle) * aimLength,
            -Math.Sin(angle) * aimLength);
        game.BeginAim(game.BallPosition);
        game.UpdateAim(pointer);
        game.ReleaseAim(pointer);
        for (var step = 0; step < 120 * 6 && game.Score == 0; step++)
            game.Step(GameTuning.FixedStep);
        if (game.Score > 0) return true;
    }
    return false;
});

if (failures.Count > 0)
{
    Console.Error.WriteLine($"Failed {failures.Count}: {string.Join(", ", failures)}");
    return 1;
}

Console.WriteLine("All 25 core tests passed.");
return 0;

void Check(string name, Func<bool> test)
{
    try
    {
        if (!test()) failures.Add(name);
    }
    catch (Exception exception)
    {
        failures.Add($"{name} ({exception.Message})");
    }
}
