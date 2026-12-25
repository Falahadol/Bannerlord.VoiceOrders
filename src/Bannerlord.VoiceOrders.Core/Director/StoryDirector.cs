using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Bannerlord.VoiceOrders.Core.Director;

public delegate Task<Story> StoryTeller(StoryQuestion question, CancellationToken cancellation);

public sealed class StoryDirector
{
    private const int RememberedStories = 6;
    private static readonly TimeSpan TellingTimeout = TimeSpan.FromMinutes(1);

    private readonly IReadOnlyList<StoryEvent> _events;
    private readonly StoryPacing _pacing;
    private readonly StoryTeller _tell;
    private readonly IStoryWorld _world;
    private readonly Random _random;
    private readonly Action<string> _report;
    private readonly Action<string> _record;
    private Task<Story>? _telling;
    private bool _isAsking;
    private string? _lastProblem;

    public StoryDirector(
        IReadOnlyList<StoryEvent> events,
        StoryPacing pacing,
        StoryTeller tell,
        IStoryWorld world,
        Random random,
        Action<string> report,
        Action<string> record)
    {
        _events = events;
        _pacing = pacing;
        _tell = tell;
        _world = world;
        _random = random;
        _report = report;
        _record = record;
    }

    public void StartDay()
    {
        if (_telling is not null || _isAsking)
        {
            return;
        }

        var today = _world.Today;
        var past = _world.OpenLog().Read();
        if (!_pacing.IsDue(past, today))
        {
            return;
        }

        var events = _events.Where(storyEvent => _world.IsInRealm || !storyEvent.NeedsRealm).ToList();
        var candidates = _pacing.FindCandidates(events, _world.ReadPeople(), past, today);
        if (candidates.Count == 0)
        {
            return;
        }

        var question = new StoryQuestion(candidates, past.Skip(past.Count - RememberedStories).ToList(), _world.Describe());
        _telling = Task.Run(() => Tell(question));
    }

    public void Tick()
    {
        if (_telling is not { IsCompleted: true } telling || !_world.IsCalm)
        {
            return;
        }

        _telling = null;
        if (telling.Status != TaskStatus.RanToCompletion)
        {
            Report(telling.Exception?.GetBaseException().Message ?? "the model did not answer in time");
            return;
        }

        var story = telling.Result;
        if (_world.IsAvailable(story.Person))
        {
            _isAsking = true;
            _world.Ask(story, answer => Finish(story, answer));
        }
    }

    private async Task<Story> Tell(StoryQuestion question)
    {
        using var cancellation = new CancellationTokenSource(TellingTimeout);
        return await _tell(question, cancellation.Token);
    }

    private void Finish(Story story, int answer)
    {
        if (!_isAsking)
        {
            return;
        }

        _isAsking = false;
        _lastProblem = null;
        var happened = story.Event.Answers[answer].Effects.Where(effect => effect.Happens(_random)).ToList();
        foreach (var effect in happened)
        {
            _world.Apply(effect, story.Person);
        }

        _world.Remember(story.Person, story.Remember(answer));
        _world.OpenLog().Add(story.Event.Id, story.Person.Id, story.Title);
        var effects = string.Join(", ", happened.Select(effect => effect.Describe(story.Person.Name)));
        _record($"director: {story.Event.Id} with {story.Person.Name}. {story.Title}. {story.Remember(answer)} [{effects}]");
    }

    private void Report(string problem)
    {
        if (problem != _lastProblem)
        {
            _report($"director could not think of an event: {problem}");
        }

        _lastProblem = problem;
    }
}
