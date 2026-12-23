/// Facts and lore that are no longer true (#394, docs/design/facts-that-end.md). After a page the model picks lines from a
/// numbered list and each pick is asked about alone, in both orders; code takes off only what both orders call ended.
module RPGGen.Core.Ended

/// A line of the record: a fact with the value it had when asked about, or a line of lore.
type Line =
    | FactLine of key: string * value: string
    | LoreLine of text: string

let text (line: Line) =
    match line with
    | FactLine(key, value) -> $"{key} = {value}"
    | LoreLine text -> text

/// The event that takes a line off. A fact goes only while it still holds the value it was asked about (Evolve).
let event (line: Line) =
    match line with
    | FactLine(key, value) -> FactEnded(key, value)
    | LoreLine text -> LoreEnded text

/// The lines to ask about after `last`, in the order the storyteller sees them: all that the world holds but those told
/// on that page and the tale of an earlier book, which is over by its nature and stays true.
let asked (world: World) (last: Page) : Line list =
    let told =
        last.Events
        |> List.choose (fun event ->
            match event with
            | FactSet(key, value) -> Some(FactLine(key, value))
            | LoreAdded text -> Some(LoreLine text)
            | _ -> None)
        |> Set.ofList

    [ for KeyValue(key, value) in world.Facts do
          FactLine(key, value)
      for text in world.Lore do
          if not (Sequel.isTale text) then
              LoreLine text ]
    |> List.filter (told.Contains >> not)

/// The most picks asked about on one page.
let maxPicks = 5

let still, ended = "STILL", "ENDED"

/// Whether the odds in each order say that a line has ended: every order was answered and leans to ENDED.
let isEnded (odds: Map<string, float> option list) =
    let leans (found: Map<string, float>) =
        match found.TryFind ended, found.TryFind still with
        | Some over, Some holds -> over > holds
        | Some _, None -> true
        | None, _ -> false

    not odds.IsEmpty && odds |> List.forall (Option.exists leans)
