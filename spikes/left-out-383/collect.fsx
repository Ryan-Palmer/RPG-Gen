// #383: everybody whom the log has beside the party on a saved page outside fights: is he in the Narrator's request (rebuilt with
// this build), in the Resolver's beat, on the page? One row for each being and page. No model. Build first.
// dotnet fsi collect.fsx <first run stamp> <last run stamp> <out.tsv>   (out.tsv holds story words: never commit it)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

/// By its name as the players' view reads it, or by a word of its name in any case ("the hand" for Skeletal Hand).
let tells (name: string) (text: string) =
    PlayersView.named name text
    || Regex.Matches(name, "[A-Za-z]{4,}")
       |> Seq.exists (fun word -> Regex.IsMatch(text, $@"\b{word.Value}(s|es)?\b", RegexOptions.IgnoreCase))

/// The whole name, without its "The", in any case.
let isWhole (name: string) (text: string) =
    text.Contains(Regex.Replace(name, "^(The|A|An) ", ""), StringComparison.OrdinalIgnoreCase)

let flat (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

type Row =
    { Run: string
      Story: string
      Page: int
      Id: string
      Name: string
      Attitude: string
      Talks: bool
      Tags: string
      InRequest: bool
      InInput: bool
      InBeat: bool
      InPage: bool
      // By the players' view's own test alone, without the loose words ("shadows" for Shadow Skulker).
      Strict: bool
      StrictBeat: bool
      Whole: bool
      WholeBeat: bool
      New: bool
      Moved: bool
      Since: int
      Text: string }

let rows =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
          if String.CompareOrdinal(run, args[0]) >= 0 && String.CompareOrdinal(run, args[1]) < 0 then
              // Whoever a page or a beat has told of by now, with the last page's number.
              yield!
                (Map.empty, Saved.turns (run, story))
                ||> List.scan (fun told turn ->
                  let more =
                      turn.After.Characters.Values
                      |> Seq.filter (fun one -> tells one.Name turn.Page.Narration)
                      |> Seq.map (fun one -> one.Id, turn.Page.Number)
                  Seq.fold (fun told (id, number) -> Map.add id number told) told more)
              |> List.zip (Saved.turns (run, story) |> List.map Some |> fun turns -> turns @ [ None ])
              |> List.collect (fun (turn, told) ->
                  match turn with
                  | Some turn when turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.After.Combat.IsNone ->
                      let page = turn.Page
                      let world = Evolve.fold turn.Before page.Events
                      let shot = page.Shot |> Option.map _.Shot |> Option.defaultValue ""
                      let writing = String.concat "\n" [ page.Beat; page.Summary; shot ]
                      let seen = PlayersView.seenOn turn.Earlier page.Events writing world

                      [ for one in World.present world do
                            if one.Kind = NonPlayer && one.Life = Alive && not (List.contains one.Id world.Party) then
                                let isMoved = turn.Before.PartyLocation <> world.PartyLocation
                                let isNew = not (turn.Before.Characters.ContainsKey one.Id)
                                let last = told.TryFind one.Id |> Option.map (fun number -> page.Number - number) |> Option.defaultValue -1
                                { Row.Run = run
                                  Story = turn.Story
                                  Page = page.Number
                                  Id = Id.character one.Id
                                  Name = one.Name
                                  Attitude = $"{one.Attitude}"
                                  Talks = Srd.talks one.StatBlock
                                  Tags = String.concat "," one.Tags
                                  InRequest = PlayersView.showsCharacter seen one.Id
                                  InInput = tells one.Name page.Input
                                  InBeat = tells one.Name page.Beat
                                  InPage = tells one.Name page.Narration
                                  Strict = PlayersView.named one.Name page.Narration
                                  StrictBeat = PlayersView.named one.Name page.Beat
                                  Whole = isWhole one.Name page.Narration
                                  WholeBeat = isWhole one.Name page.Beat
                                  New = isNew
                                  Moved = isMoved
                                  Since = last
                                  Text = flat page.Narration } ]
                  | _ -> []) ]
    // A story told again from a saved page holds the same pages: each once.
    |> List.distinctBy (fun row -> row.Text, row.Id)

File.WriteAllLines(
    args[2],
    "run\tstory\tpage\tid\tname\tattitude\ttalks\ttags\trequest\tinput\tbeat\tinpage\tnew\tmoved\tsince\tstrict\tstrictbeat\twhole\twholebeat"
    :: [ for row in rows -> $"{row.Run}\t{row.Story}\t{row.Page}\t{row.Id}\t{row.Name}\t{row.Attitude}\t{row.Talks}\t{row.Tags}\t{row.InRequest}\t{row.InInput}\t{row.InBeat}\t{row.InPage}\t{row.New}\t{row.Moved}\t{row.Since}\t{row.Strict}\t{row.StrictBeat}\t{row.Whole}\t{row.WholeBeat}" ]
)

let share (these: Row list) (test: Row -> bool) = let hits = these |> List.filter test |> List.length in $"{hits}/{these.Length} ({100 * hits / max 1 these.Length}%%)"
let pages = rows |> List.map _.Text |> List.distinct |> List.length
printfn "rows %d on %d pages with somebody there" rows.Length pages
let shown = rows |> List.filter _.InRequest
printfn "in the request %s" (share rows _.InRequest)

let line (name: string) (these: Row list) =
    printfn "%-34s page tells %-18s beat tells %-18s | beat yes: page %-16s | beat no: page %s" name (share these _.InPage) (share these _.InBeat) (share (these |> List.filter _.InBeat) _.InPage) (share (these |> List.filter (_.InBeat >> not)) _.InPage)

printfn "\n-- everybody in the request"
line "all" shown
for attitude, these in shown |> List.groupBy _.Attitude do line attitude these
for talks, these in shown |> List.groupBy _.Talks do line $"talks {talks}" these
line "the player's words name them" (shown |> List.filter _.InInput)
line "not named by the player" (shown |> List.filter (_.InInput >> not))
for since in [ -1; 1; 2; 3; 4; 5 ] do line $"last told {since} pages ago" (shown |> List.filter (fun row -> not row.New && (if since = 5 then row.Since >= 5 else row.Since = since)))
line "made on this page" (shown |> List.filter _.New)
line "a departed or like tag" (shown |> List.filter (fun row -> Regex.IsMatch(row.Tags, "depart|gone|fled|left|vanish|disappear|away|retreat|escap")))
printfn "\n-- Hostile only, by when last told"
let foes = shown |> List.filter (fun row -> row.Attitude = "Hostile")
for since in [ -1; 1; 2; 3; 4; 5 ] do line $"last told {since} pages ago" (foes |> List.filter (fun row -> not row.New && (if since = 5 then row.Since >= 5 else row.Since = since)))
printfn "\ntags of these kinds: %A" (shown |> List.collect (fun row -> row.Tags.Split ',' |> List.ofArray) |> List.filter (fun tag -> Regex.IsMatch(tag, "depart|gone|fled|left|vanish|disappear|away|retreat|escap")) |> List.countBy id |> List.sortByDescending snd |> List.truncate 25)

printfn "\n-- by the strict test"
for attitude, these in shown |> List.groupBy _.Attitude do
    printfn "%s: page %s, beat %s; page by a loose word only %d; beat yes: page %s; beat no: page %s" attitude (share these _.Strict) (share these _.StrictBeat) (these |> List.filter (fun row -> row.InPage && not row.Strict) |> List.length) (share (these |> List.filter _.StrictBeat) _.Strict) (share (these |> List.filter (_.StrictBeat >> not)) _.Strict)
