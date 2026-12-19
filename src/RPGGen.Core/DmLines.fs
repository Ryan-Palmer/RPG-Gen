/// The DM's own lines that must not reach the players' words (#239, docs/design/resolver-view.md): what the Resolver
/// reads in its note to decide what happens, never to tell. A Resolver op that writes one into the world (lore, a
/// description, a quest) is caught here by code, not by asking the model; the page's beat, summary and shot lose the
/// sentence that copies one. Lines meant to reach the players are left out: clues and leads (planted to be found),
/// earned truths (to come out plainly), complications (they happen in front of the party), the scene question (the DM's
/// framing of what is already in front of them), the next turn when it is due and the cast the note offers by name.
module RPGGen.Core.DmLines

/// One DM line, with what it is (for the rejection's words and the eval).
type Line =
    | Truth of string
    | Beat of string
    | Role of string
    | Agenda of string
    | Meanwhile of string

let text (line: Line) =
    match line with
    | Truth text
    | Beat text
    | Role text
    | Agenda text
    | Meanwhile text -> text

let private kind (line: Line) =
    match line with
    | Truth _ -> "a secret the party has not earned"
    | Beat _ -> "a story beat not reached"
    | Role _ -> "a cast role"
    | Agenda _ -> "what someone wants"
    | Meanwhile _ -> "what happens away from the party"

/// The lines kept from the players before a page (`world`: before it).
let guarded (world: World) : Line list =
    let notebook = world.Notebook
    let offeredRoles = StoryArc.due world |> List.map _.Role |> Set.ofList

    let offeredBeat =
        StoryArc.nextTurn world |> Option.map (fun beat -> beat.Key) |> Option.toList |> Set.ofList

    [ for secret in notebook.Secrets do
          if not (Notebook.earned secret) then
              Truth secret.Truth
      match world.Arc with
      | Some arc ->
          for beat in arc.Beats do
              if beat.Reached.IsNone && not (offeredBeat.Contains beat.Key) then
                  Beat beat.What

          for entry in arc.Cast do
              if entry.Bound.IsNone && not (offeredRoles.Contains entry.Role) then
                  Role entry.Role
      | None -> ()
      for KeyValue(_, wants) in notebook.Agendas do
          Agenda wants
      for note in notebook.Pending do
          match note with
          | DmNote.Meanwhile step -> Meanwhile step
          | _ -> () ]

/// Words long enough to carry a phrase: a run counts only with this many words that are not stop words, so a shared
/// "at the base of the" or "in the shadows of the" is never a copy.
let private contentWords = 3

let private runLength = 5

/// A text's 5-word runs that carry a phrase (lower-cased, letters and apostrophes only, as `Text.words`).
let runs (text: string) =
    Text.words text
    |> Array.windowed runLength
    |> Array.filter (fun window ->
        window |> Array.filter (Pacing.stopWords.Contains >> not) |> Array.length >= contentWords)
    |> Array.map (String.concat " ")
    |> Set.ofArray

/// What the players already have: runs in these texts are never a copy (a scene borrowed from a page they read).
type Known = Set<string>

let known (texts: string seq) : Known = texts |> Seq.map runs |> Set.unionMany

/// The guarded line `text` copies: a run of one of `lines` that the players do not already have.
let copied (lines: Line list) (known: Known) (written: string) =
    let fresh = Set.difference (runs written) known

    if fresh.IsEmpty then
        None
    else
        lines |> List.tryFind (fun line -> not (Set.intersect fresh (runs (text line))).IsEmpty)

/// The rejection's words: say what the party meets, not the DM's line.
let reason (field: string) (line: Line) =
    $"{field} copies {kind line} from your notes; write only what the party can see or learn here"

/// `text` without the sentences that copy a guarded line (the beat, the summary, the shot).
let strip (lines: Line list) (known: Known) (text: string) =
    let sentences =
        System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+")
        |> Array.filter (fun sentence -> sentence.Trim() <> "")

    let kept = sentences |> Array.filter (fun sentence -> (copied lines known sentence).IsNone)

    if kept.Length = sentences.Length then text else String.concat " " kept

/// What the players have before a page: the words of every page they read (narration, summary, shot), the places the
/// party has been and the party's own sheets.
let knownBefore (pages: Page list) (world: World) : Known =
    let visited = pages |> Seq.collect _.Events |> Evolve.visited

    known (
        [ for page in pages do
              page.Narration
              page.Summary
              yield! page.Shot |> Option.map _.Shot |> Option.toList
          for place in visited do
              match world.Locations.TryFind place with
              | Some location -> location.Description
              | None -> ()
          for id in world.Party do
              match world.Characters.TryFind id with
              | Some character ->
                  character.Concept
                  character.Description
              | None -> () ]
    )

/// What the Resolver's guard holds for a page (`Decide.Context.Secrets`): the guarded lines and what the players have.
type Guard = { Lines: Line list; Known: Known }

let guardFor (pages: Page list) (world: World) =
    { Lines = guarded world
      Known = knownBefore pages world }

/// An op judged against the guard. Something made keeps its name for any field that copies a line (the cast the note
/// offers still comes in, with a plain look); lore, a new description or a quest's words that copy one are refused,
/// and the repair pass writes them again.
let check (guard: Guard) (op: Op) : Result<Op, string> =
    let copiedIn = copied guard.Lines guard.Known
    let plain name (field: string) = if (copiedIn field).IsSome then name else field

    let refuse field (written: string) =
        match copiedIn written with
        | Some line -> Error(reason field line)
        | None -> Ok op

    match op with
    | CreateCharacter spec ->
        Ok(
            CreateCharacter
                { spec with
                    Description = plain spec.Name spec.Description
                    Visual = plain spec.Name spec.Visual }
        )
    | CreateItem spec ->
        Ok(
            CreateItem
                { spec with
                    Description = plain spec.Name spec.Description }
        )
    | CreateLocation spec ->
        Ok(
            CreateLocation
                { spec with
                    Description = plain spec.Name spec.Description
                    Visual = plain spec.Name spec.Visual }
        )
    | AddLore written -> refuse "AddLore" written
    | UpdateDescription(_, written) -> refuse "UpdateDescription" written
    | StartQuest(title, goal) -> refuse "StartQuest" (title + ". " + goal)
    | UpdateQuest(_, note) -> refuse "UpdateQuest" note
    | CompleteQuest(_, outcome)
    | FailQuest(_, outcome) -> refuse "the quest's outcome" outcome
    | _ -> Ok op
