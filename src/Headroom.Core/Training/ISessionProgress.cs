namespace Headroom.Core.Training;

/// <summary>What every kind of session tells the rest of the app: where it stands and its points.</summary>
public interface ISessionProgress
{
    ExerciseKind Kind { get; }

    int LevelNumber { get; }

    int QuestionCount { get; }

    /// <summary>Index of the current question; equals <see cref="QuestionCount"/> once finished.</summary>
    int CurrentIndex { get; }

    int AnsweredCount { get; }

    int Points { get; }

    int MaxPoints { get; }

    bool IsFinished { get; }
}
