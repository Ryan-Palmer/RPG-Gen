// #434: one case for the readers, made the same way from saved pages (wanted.fsx) and from replayed ones (replay.fsx).
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// Words for one thing. A rough list, for finding cases only.
let kinds =
    [ "boat", "boat|skiff|gondola|rowboat|rowing boat|dinghy|barge|raft|punt|vessel|ship|sloop|cutter|launch"
      "wreck", "wreck|wreckage|hull"
      "box", "crate|chest|box|casket|coffer|strongbox|trunk"
      "barrel", "barrel|cask|keg"
      "bag", "sack|satchel|bag|pack|bundle|parcel|package|pouch"
      "cart", "cart|wagon|carriage|sledge"
      "bell", "bell"
      "chain", "chain|rope|net"
      "light", "lantern|lamp|torch"
      "paper", "letter|ledger|map|scroll|book|journal|note|page|parchment"
      "stone", "stone|slab|idol|statue|altar"
      "compass", "compass"
      "key", "key"
      "body", "body|corpse" ]
    |> List.map (fun (kind, words) -> kind, Regex($@"\b({words})(e?s)?\b", RegexOptions.IgnoreCase))

let kindsIn (text: string) = kinds |> List.filter (fun (_, words) -> words.IsMatch text) |> List.map fst |> Set.ofList
let has (kind: string) (text: string) = (kinds |> List.find (fst >> (=) kind) |> snd).IsMatch text

/// What the state has under a kind's words: things, places and people.
let held (world: World) (kind: string) =
    [ for item in world.Items.Values do
          if has kind item.Name then $"item: {item.Name}"
      for place in world.Locations.Values do
          if has kind place.Name then $"place: {place.Name}"
      for character in world.Characters.Values do
          if has kind character.Name then $"character: {character.Name}" ]

/// The page on which the player's words name the thing of this `kind`, with all of the story's turns that are at hand.
let caseOf (id: string) (kind: string) (event: string) (turns: Saved.Turn list) (turn: Saved.Turn) =
    {| Id = id
       Kind = kind
       Event = event
       Opening = (List.head turns.Head.Earlier).Narration
       Between = turn.Earlier.Tail |> List.map (fun page -> $"> {page.Input}\n{page.Narration}")
       Input = turn.Page.Input
       Actions = turn.Page.Actions
       Rolls = turn.Page.Rolls
       Requested = turn.Page.Requested |> List.map (Json.serialize)
       Rejected = turn.Page.Rejected
       HeldBefore = held turn.Before kind
       HeldAfter = held turn.After kind
       HeldLater = (List.last turns).After |> fun last -> held last kind
       NewItems = [ for item in turn.After.Items.Values do if not (turn.Before.Items.ContainsKey item.Id) then item.Name ]
       Beat = turn.Page.Beat
       Narration = turn.Page.Narration
       Next = turns |> List.filter (fun later -> later.Page.Number > turn.Page.Number) |> List.truncate 2 |> List.map (fun later -> $"> {later.Page.Input}\n{later.Page.Narration}")
       NextItems = [ for item in (List.last turns).After.Items.Values do if not (turn.After.Items.ContainsKey item.Id) then item.Name ] |}
