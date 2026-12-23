/// Portraits that change with the character (#44). A character's look is their frozen `Visual` (written once for what
/// the DM's arc made, #243: LookWritten), and once a page
/// has updated their description (UpdateDescription), "Now: " and that description. Each look gets its own portrait
/// (same seed, new prompt): the first at portraits/<id>.png, later ones at portraits/<id>/<hash of the look>.png, so a
/// file on disk is always the picture of the look it is named for (DECISIONS, 9 Dec). Pure: paths, never files.
module RPGGen.Engine.Portraits

open System
open System.Security.Cryptography
open System.Text
open RPGGen.Core

/// A sentence that ends with a full stop.
let sentence (text: string) =
    let trimmed = text.Trim()

    if trimmed = "" || ".!?".Contains trimmed[trimmed.Length - 1] then trimmed else trimmed + "."

/// How a character is drawn from their sheet alone: their `Visual`, or their description when they have none.
let looks (character: Character) =
    if String.IsNullOrWhiteSpace character.Visual then
        character.Description.Trim()
    else
        character.Visual.Trim()

/// One look of a character: the text that draws them, and the page it began on.
type Look = { Page: int; Text: string }

/// Between a character's `Visual` and what a page has since changed, in a look.
let updateMark = " Now: "

/// How a character is drawn: their `looks`, plus their description once a page has updated it.
let private lookOf (updated: Set<CharacterId>) (character: Character) =
    if updated.Contains character.Id && not (String.IsNullOrWhiteSpace character.Visual) then
        $"{sentence character.Visual}{updateMark}{sentence character.Description}"
    else
        looks character

type private Folded =
    { World: World
      Updated: Set<CharacterId>
      Looks: Map<CharacterId, Look list> } // newest first while folding

/// A page's events in the two parts a picture sees apart (#243): its own and its asides' (the page's picture is drawn
/// after them), then the DM's step after it (`Arced`, `Plotted`: after the picture). A look written in the DM's step is
/// a new look even on the page that made its owner, so the portrait drawn for the page's picture is never taken for it.
let private parts (page: Page) =
    let own = page.Events @ (page.Asides |> Option.defaultValue [] |> List.collect _.Events)
    let all = Evolve.pageEvents page
    [ own; all |> List.skip own.Length ]

/// Every character's looks over the pages, oldest first: one for the page they appear on, and one more for each page
/// whose events change how they are drawn. A level-up or a non-visual change to the sheet adds none.
let looksOf (pages: Page seq) : Map<CharacterId, Look list> =
    let step (folded: Folded) (page: Page, events: Event list) =
        let world = Evolve.fold folded.World events

        let updated =
            events
            |> List.fold
                (fun updated event ->
                    match event with
                    | DescriptionUpdated(EntityRef.Character id, _) -> Set.add id updated
                    | _ -> updated)
                folded.Updated

        let looks =
            world.Characters.Values
            |> Seq.fold
                (fun (looks: Map<CharacterId, Look list>) character ->
                    let text = lookOf updated character

                    match looks |> Map.tryFind character.Id with
                    | Some(latest :: _) when latest.Text = text -> looks
                    | earlier ->
                        looks
                        |> Map.add character.Id ({ Page = page.Number; Text = text } :: Option.defaultValue [] earlier))
                folded.Looks

        { World = world
          Updated = updated
          Looks = looks }

    pages
    |> Seq.sortBy _.Number
    |> Seq.collect (fun page -> parts page |> List.map (fun events -> page, events))
    |> Seq.fold
        step
        { World = Evolve.empty
          Updated = Set.empty
          Looks = Map.empty }
    |> _.Looks
    |> Map.map (fun _ looks -> List.rev looks)

/// The first look's portrait: where every portrait lived before #44.
let original (CharacterId id) = $"portraits/{id}.png"

let private hashOf (text: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexStringLower |> _.Substring(0, 12)

/// The portrait of a character's look number `index` (0 is the first), relative to the story folder.
let path (CharacterId id as character) (index: int) (look: Look) =
    if index = 0 then original character else $"portraits/{id}/{hashOf look.Text}.png"

/// The portrait of the look that reads `text`, of a character with these looks (oldest first). None if they never looked so.
let pathOf (id: CharacterId) (looks: Look list) (text: string) : string option =
    looks
    |> List.tryFindIndex (fun look -> look.Text = text)
    |> Option.map (fun index -> path id index looks[index])

/// Every look's portrait of every character, oldest first.
let paths (pages: Page seq) : Map<CharacterId, string list> =
    looksOf pages |> Map.map (fun id looks -> looks |> List.mapi (path id))

/// Every portrait the pages own, whether drawn or not.
let allPaths (pages: Page seq) : Set<string> = paths pages |> Map.values |> Seq.concat |> Set.ofSeq

/// Each character's look on page `number` (after its events), with that look's portrait.
let at (pages: Page seq) (number: int) : Map<CharacterId, string * Look> =
    pages
    |> Seq.filter (fun page -> page.Number <= number)
    |> looksOf
    |> Map.map (fun id looks ->
        let index = looks.Length - 1
        let latest = List.last looks
        path id index latest, latest)

/// The character as their look draws them: `Visual` set to the look, so `looks` gives it to every prompt.
let drawn (look: Look) (character: Character) = { character with Visual = look.Text }
