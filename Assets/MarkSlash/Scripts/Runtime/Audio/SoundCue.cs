namespace MarkSlash.Audio
{
    // Stored by number in Sounds.asset: add new cues at the end.
    public enum SoundCue
    {
        StrokeStart,
        RecognizeSuccess,
        RecognizeFail,
        EnemyDefeat,
        // Graded: step 0 is a combo of 2, step 7 a combo of 9 or more.
        Combo,
        Damage,
        BossDefeat,
        StageClear,
        GameOver,
        Button,
        // Graded: step 0 is the first plate, step 2 the last one (the enemy falls).
        ArmorBreak,
        // Two or more enemies fell to one stroke (instead of Enemy Defeat).
        DefeatMulti,
        // Loops while a stroke is being drawn.
        StrokeLoop,
        BossAppear,
        BossHit,
        StageStart,
        // Graded: one step per star shown on the clear screen.
        Star,
        UiBack,
        Transition,
    }

    public enum MusicCue
    {
        None,
        Title,
        Stage,
        Boss,
    }
}
