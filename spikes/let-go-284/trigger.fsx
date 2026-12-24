/// #284, offline: where code would ask "has the hero let go of it?", on every distinct turn page off a fight round.
/// It asks about a thing the actor holds, which no op of the page touches, when the page has one of:
///   words  the player's clause or the act's intent names the thing beside a word of letting go
///   dice   the actor's own check or contest failed, the act's intent names the thing, and a sentence of the beat names it beside a slip
/// Never for an attack, a refused act, or a loss that only the page tells.
///   dotnet fsi spikes/let-go-284/trigger.fsx <since> [until] [stories.txt] > out
#load "../condition-sources-281/pages.fsx"

open System
open System.Collections.Generic
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open Pages

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let list = args |> List.tryItem 1 |> Option.map (File.ReadAllLines >> Array.filter ((<>) "") >> Array.map (fun line -> let parts = line.Trim().Split ' ' in parts[0], parts[1], int parts[2]) >> Set.ofArray)
let left = [ "395"; "-272-"; "-331-"; "-336-"; "-228-"; "exploit"; "-398-"; "-311" ]

let turns =
    match list with
    | Some wanted ->
        let runs = wanted |> Set.map (fun (run, _, _) -> run)
        load runs.Contains |> List.filter (fun turn -> wanted.Contains(turn.Run, turn.Scenario, turn.Seed))
    | None -> load (fun name -> String.CompareOrdinal(name, args[0]) >= 0 && not (left |> List.exists name.Contains))
    |> List.sortBy (fun turn -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number)

let seen = HashSet<string>()
let fresh = turns |> List.filter (fun turn -> seen.Add(turn.Scenario + turn.Page.Narration + turn.Page.Beat))

let lettingGo = Regex(@"\b(throw|toss|fling|hurl|drop|discard|abandon|releas|let(s|ting)? go|put(s|ting)?\b.{1,30}\bdown|set(s|ting)?\b.{1,30}\bdown|lay(s|ing)?\b.{1,30}\bdown|leav(e|es|ing)|cast(s|ing)?\b.{1,20}\b(aside|away)|chuck|lob|slid(e|es|ing))", RegexOptions.IgnoreCase)

let slipping = Regex(@"\b(slip|drop|fall|fell|clatter|tumbl|roll(s|ed|ing)?\b|drift|vanish|disappear|torn|tears|tore|los(es|t|ing)|knock|skitter|sink|sank|swallow|swept|sweep|wrench|snatch|flies|flew|slid|plung|leav|left|out of (his|her|their) (hand|grasp|grip)|from (his|her|their) (hand|grasp|grip|fingers)|through (his|her|their) (hand|grasp|grip|fingers))", RegexOptions.IgnoreCase)

let words (item: Item) =
    let name = Regex.Replace(item.Name.ToLowerInvariant(), @"\(.*?\)| of .*$", "").Trim()
    let last = name.Split([| ' '; '-' |], StringSplitOptions.RemoveEmptyEntries) |> Array.last
    let last = if last.EndsWith "ss" then last else last.TrimEnd 's'
    if last.EndsWith "sword" then [ last; "sword"; "blade"; "weapon" ] elif item.Kind.IsWeapon then [ last; "weapon" ] else [ last ]

let names (item: Item) (text: string) = words item |> List.exists (fun word -> Regex.IsMatch(text, $@"\b{Regex.Escape word}s?\b", RegexOptions.IgnoreCase))
let clauses (text: string) = Regex.Split(text, @"[,.;]|\bwhile\b|\band then\b") |> Array.toList

let touched (turn: Turn) id =
    turn.Page.Requested |> List.exists (function TransferItem(moved, _) | DestroyItem(moved, _) -> moved = id | _ -> false)

let asks =
    [ for turn in fresh do
          if turn.Page.Round.IsNone then
              for action in turn.Page.Actions do
                  let plays = match action.Kind with Check _ | Contest _ | NoRoll _ -> true | _ -> false
                  let hero = turn.Before.Characters.TryFind action.Actor
                  if plays && hero.IsSome && List.contains action.Actor turn.Before.Party then
                      let first = hero.Value.Name.Split(' ')[0]
                      let mine = action.Intent :: (clauses turn.Page.Input |> List.filter (fun clause -> clause.Contains(first, StringComparison.OrdinalIgnoreCase)))
                      let failed = turn.Page.Rolls |> List.exists (function Checked(who, _, _, _, ok) -> who = action.Actor && not ok | Contested(who, _, _, _, ok) -> who = action.Actor && not ok | _ -> false)
                      for item in World.itemsHeldBy action.Actor turn.Before |> List.filter (fun item -> not (item.Tags.Contains "destroyed")) do
                          let byWords = mine |> List.exists (fun text -> names item text && lettingGo.IsMatch text)
                          let told = Regex.Split(turn.Page.Beat, @"(?<=[.!?])\s+") |> Array.exists (fun sentence -> names item sentence && slipping.IsMatch sentence)
                          let byDice = failed && names item action.Intent && told
                          if (byWords || byDice) && not (touched turn item.Id) then
                              turn, first, item, byWords, byDice ]
    |> List.distinctBy (fun (turn, first, item, _, _) -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number, first, item.Id)

printfn "%d distinct turn pages, %d off a round" fresh.Length (fresh |> List.filter (fun turn -> turn.Page.Round.IsNone)).Length
let pages some = some |> List.distinctBy (fun (turn: Turn, _, _, _, _) -> turn.Run, turn.Scenario, turn.Seed, turn.Page.Number) |> List.length
printfn "questions %d on %d pages; by words %d, by dice alone %d" asks.Length (pages asks) (asks |> List.filter (fun (_, _, _, byWords, _) -> byWords)).Length (asks |> List.filter (fun (_, _, _, byWords, _) -> not byWords)).Length
for turn, first, item, byWords, byDice in asks do
    let flags = (if byWords then "words " else "") + (if byDice then "dice" else "")
    printfn "\n%s %s s%d p%d | %s: %s | %s\n  PLAYER %s\n  BEAT %s" turn.Run turn.Scenario turn.Seed turn.Page.Number first item.Name flags turn.Page.Input turn.Page.Beat
