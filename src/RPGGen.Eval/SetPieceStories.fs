/// Set pieces over saved stories (#275, docs/design/set-pieces.md section 12): what became of each, for the marks P and S,
/// and the arcs the drafting call is tried on, for the marks D. Reads pages only; no model.
module RPGGen.Eval.SetPieceStories

open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Engine

/// What became of a story's set piece.
type Fate =
    {
        /// The story has a set piece at all.
        Drafted: bool
        /// The pages the party began at it with the way shut.
        FacedOn: int list
        PartsMet: int
        Alarms: int
        /// The page its guards woke on.
        Woke: int option
        Won: (int * Way) option
        /// Its hints the notebook was given.
        Hints: int
        /// Seconds of its questions on each faced page with two actions or more.
        Seconds: float list
        /// The faced pages on which the way stayed shut, for a reader (mark P4).
        Shut: Page list
    }

/// `pages`: the whole story, the opening first.
let fate (pages: Page list) : Fate =
    let world = Evolve.ofPages pages

    let piece = world.Arc |> Option.bind (fun arc -> arc.Beats |> List.tryPick _.SetPiece)

    let faced =
        List.zip pages (Pacing.worldsOf pages)
        |> List.pairwise
        |> List.filter (fun ((_, before), _) -> (StoryArc.facing before).IsSome)
        |> List.map (fun (_, (page, _)) -> page)

    let count test = pages |> List.collect Evolve.pageEvents |> List.filter test |> List.length
    let lessons = piece |> Option.map (_.Parts >> List.map _.Hint.Lesson) |> Option.defaultValue []

    { Drafted = piece.IsSome
      FacedOn = faced |> List.map _.Number
      PartsMet = count _.IsPartMet
      Alarms = count _.IsAlarmRaised
      Woke =
        pages
        |> List.tryFind (fun page ->
            page.Events |> List.exists _.IsAlarmRaised && page.Events |> List.exists _.IsFightBegan)
        |> Option.map _.Number
      Won = piece |> Option.bind _.Won
      Hints =
        world.Notebook.Secrets
        |> List.filter (fun secret -> List.contains secret.Truth lessons)
        |> List.length
      Seconds =
        faced
        |> List.filter (fun page -> page.Actions.Length > 1)
        |> List.map (fun page -> [ "partcheck"; "trycheck" ] |> List.choose page.Timings.TryFind |> List.sum)
      Shut = faced |> List.filter (fun page -> not (page.Events |> List.exists _.IsSetPieceWon)) }

/// The story as it was right after its first act's routes, where the drafting call comes: the world, the arc and the
/// act's beats. None: no arc, or an older one that kept its act another way.
let beforeDraft (pages: Page list) : (World * Arc * Beat list) option =
    let opening = pages |> List.truncate 1 |> List.collect _.Events

    opening
    |> List.tryFindIndex _.IsActDetailed
    |> Option.bind (fun index ->
        let world = Evolve.fold Evolve.empty (List.truncate (index + 1) opening)

        world.Arc
        |> Option.map (fun arc -> world, arc, StoryArc.beatsOf 1 arc |> List.filter (_.Turn >> not)))
