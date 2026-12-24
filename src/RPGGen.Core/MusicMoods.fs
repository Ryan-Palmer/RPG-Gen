/// The mood of the music behind each page (#47, docs/design/music.md), worked out by code from what the log already
/// records: no model call and nothing stored. What happened on the page decides first (a fight, a death, a win, a long
/// rest); otherwise the mood words the Resolver wrote for the illustrator do.
module RPGGen.Core.MusicMoods

open System

type MusicMood =
    | Calm
    | Mystery
    | Tension
    | Peril
    | Battle
    | Sorrow
    | Triumph

let all = [ Calm; Mystery; Tension; Peril; Battle; Sorrow; Triumph ]

/// The mood's name in file names and on the page: "calm".
let key (mood: MusicMood) = (string mood).ToLowerInvariant()

/// The starts of the words that name a mood in `Shot.Mood`, from the words saved runs used.
let private wordStarts =
    [ Calm,
      [ "calm"
        "cozy"
        "cosy"
        "warm"
        "peace"
        "seren"
        "tranquil"
        "gentle"
        "intima"
        "reliev"
        "hopeful" ]
      Mystery,
      [ "myster"
        "myst"
        "eerie"
        "ether"
        "magic"
        "secret"
        "curio"
        "investigat"
        "surreal"
        "ancient"
        "spirit" ]
      Tension, [ "ominous"; "forebod"; "suspic"; "watchful"; "oppress"; "menac"; "threat"; "unsettl"; "paranoi" ]
      Peril,
      [ "despera"
        "frantic"
        "chao"
        "violen"
        "panic"
        "urgent"
        "terrif"
        "precarious"
        "peril"
        "hectic" ]
      Sorrow,
      [ "melanchol"
        "somber"
        "sombre"
        "grim"
        "lonel"
        "hopeless"
        "desolat"
        "bleak"
        "trag"
        "mourn" ]
      Triumph, [ "triumph"; "victor"; "jubil"; "celebrat"; "reward" ] ]

/// Words on most pages (over half are "tense"): they name a mood only when no other word does.
let private commonStarts = [ "tens"; "claustrophob" ]

let private startsWithAny (starts: string list) (word: string) =
    starts |> List.exists (fun start -> word.StartsWith(start, StringComparison.Ordinal))

/// The mood a page's mood words name: the first word that names one, else Tension for a common word, else none.
let ofWords (words: string) : MusicMood option =
    let words =
        words.ToLowerInvariant().Split([| ' '; ','; '.'; ';'; '-' |], StringSplitOptions.RemoveEmptyEntries)
        |> List.ofArray

    words
    |> List.tryPick (fun word ->
        wordStarts
        |> List.tryPick (fun (mood, starts) -> if startsWithAny starts word then Some mood else None))
    |> Option.orElse (if words |> List.exists (startsWithAny commonStarts) then Some Tension else None)

/// Whether a party member died on the page.
let private memberDied (after: World) (page: Page) =
    page.Events
    |> List.exists (function
        | LifeChanged(who, Dead) -> List.contains who after.Party
        | _ -> false)

/// The mood what happened on the page decides, given the world as the page ends and whether a party member has died on it
/// or earlier in the fight it is part of.
let private ofFacts (after: World) (mourning: bool) (page: Page) : MusicMood option =
    let happened (pick: Event -> bool) = page.Events |> List.exists pick

    let won =
        happened (function
            | FightEnded FightEnd.Won
            | QuestEnded(_, Completed _) -> true
            | _ -> false)

    // A fight keeps its music until it ends, whoever falls in it.
    if World.partyDead after then
        Some Sorrow
    elif after.Combat.IsSome then
        Some Battle
    elif mourning then
        Some Sorrow
    elif won then
        Some Triumph
    // The next book's page 0 holds what happened in the last one (#223): its own words name its mood.
    elif happened _.IsSecretsCarried then
        None
    // Foes across the road, also after a night on the way (#348).
    elif
        happened (function
            | RoadStopped stop -> stop.Kind.IsThreat
            | _ -> false)
    then
        Some Tension
    elif happened _.IsLongRestEnded then
        Some Calm
    else
        None

/// How the music stands after a page: its mood, whether the next words to name one change it at once (facts set it, or the
/// party moved on a page with no such words: a journey's), and what the page's words named.
type private Standing =
    {
        Mood: MusicMood
        Loose: bool
        Named: MusicMood option
        /// A party member has died in the fight still going on.
        Mourning: bool
    }

/// Each page's mood, in page order. Facts change the music at once. Words change it only when the scene has changed (the
/// party moved, on this page or on one before it that named no mood, or the last page's mood came from facts) or two pages running name the same mood, so it does not
/// change on every page. A page that names no mood keeps the last one.
let ofPages (pages: Page list) : MusicMood list =
    let next (before: World, last: Standing option) (page: Page) =
        let after = Evolve.fold before (Evolve.pageEvents page)
        let named = page.Shot |> Option.bind (fun shot -> ofWords shot.Mood)

        let mourning = memberDied after page || last |> Option.exists _.Mourning
        let moves = page.Events |> List.exists _.IsPartyMoved
        let decided = ofFacts after mourning page

        let mood =
            match decided, last with
            | Some mood, _ -> mood
            | None, None -> named |> Option.defaultValue Calm
            | None, Some last ->
                let changes = last.Loose || last.Named = named || moves

                if changes then named |> Option.defaultValue last.Mood else last.Mood

        let standing =
            { Mood = mood
              Loose = decided.IsSome || named.IsNone && (moves || last |> Option.exists _.Loose)
              Named = named
              Mourning = mourning && after.Combat.IsSome }

        standing.Mood, (after, Some standing)

    pages |> List.mapFold next (Evolve.empty, None) |> fst
