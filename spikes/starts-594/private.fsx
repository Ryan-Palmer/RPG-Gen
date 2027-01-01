// Every way to start a story from the player's own files (#594): known lands, campaigns and library heroes. No model.
//   dotnet build tests/RPGGen.Server.Tests
//   dotnet fsi spikes/starts-594/private.fsx <worlds> <characters> <report file, in an ignored folder>
// Names go to the report file only; what is printed is counts.
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/Giraffe.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Server.dll"
#r "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0/RPGGen.Server.Tests.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Server.Tests

let worlds, characters, report =
    match List.tail (List.ofArray fsi.CommandLineArgs) with
    | [ worlds; characters; report ] -> worlds, characters, report
    | _ -> failwith "usage: private.fsx <worlds> <characters> <report file>"

let ours = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "campaigns")
let campaigns, unreadCampaigns = CampaignStore.all [ ours; Path.Combine(worlds, "campaigns") ]
let known, unreadLands = RegionStore.openings worlds
let library, unreadHeroes = CharacterStore.list (CharacterStore.LibraryRoot characters)
let backend, _, _ = Backend.live Llm.defaults campaigns known [] (fun () -> []) (fun _ -> false)
let start = Starts.start campaigns known backend
let cards = backend.Tales @ backend.Lands |> List.distinctBy _.Key

/// The library's heroes as the form sends them. It asks for pronouns that a file does not have.
let heroes =
    library
    |> List.filter (fun kept -> (CharacterLibrary.faults kept.Character).IsEmpty) // the page brings no other
    |> List.map (fun kept ->
        { kept.Character.Hero with
            Pronouns = kept.Character.Hero.Pronouns |> Option.orElse (Some Pronouns.They) })

if heroes.Length < Creation.maxParty then
    failwith $"{heroes.Length} sound heroes in the library: a full party needs {Creation.maxParty}"

let checkedStart what card party =
    match start card party with
    | Error reasons -> [ for reason in reasons -> "refused", $"{card.Key}, {what}: {reason}" ]
    | Ok events -> [ for fault in Starts.faults events -> "fault", $"{card.Key}, {what}: {fault}" ]

let own = cards |> List.collect (fun card -> checkedStart "its own" card None)

let alone =
    List.allPairs cards heroes
    |> List.collect (fun (card, hero) -> checkedStart hero.Name card (Some [ hero ]))

let parties =
    [ for index, card in List.indexed cards do
          for count in 2 .. Creation.maxParty do
              for turn in 0..11 do
                  let party = [ for place in 0 .. count - 1 -> heroes[(index * 7 + turn * 5 + place) % heroes.Length] ]

                  let names = party |> List.map _.Name |> String.concat " and "
                  yield! checkedStart names card (Some party) ]

let plan =
    campaigns
    |> List.pick (fun ready ->
        ready.Events
        |> List.tryPick (function
            | ArcDrafted arc when arc.Acts.Length = 3 -> Some arc
            | _ -> None))

let lands = known |> List.map _.Land

let marches =
    [ for home in lands do
          let world = NextLand.begun home.Spec |> Result.map (Evolve.fold Evolve.empty)
          let chains = Starts.chains lands home

          if chains.IsEmpty then
              yield "no march", home.Name

          for second, third in chains do
              match world with
              | Error reasons -> yield "march fault", $"{home.Name}: {reasons}"
              | Ok world ->
                  yield "march", ""

                  for fault in Starts.marchFaults lands plan world (second, third) do
                      yield "march fault", $"{home.Name}, {second.Name}, {third.Name}: {fault}" ]

let unread =
    [ for file in unreadCampaigns do
          yield "unread campaign", $"{file.File}: {file.Reasons}"
      for file in unreadLands do
          yield "unread land", $"{file.File}: {file.Reason}"
      for file in unreadHeroes do
          yield "unread hero", $"%A{file}"
      for kept in library do
          for fault in CharacterLibrary.faults kept.Character do
              yield "hero with a fault", $"{kept.Id}: {fault}" ]

printfn
    $"{cards.Length} cards ({known.Length} known lands, {campaigns.Length} campaigns), {heroes.Length} library heroes"

let sizes =
    [ for card in cards do
          for first in 0 .. heroes.Length - Creation.maxParty do
              match start card (Some(List.truncate Creation.maxParty (List.skip first heroes))) with
              | Ok events -> Starts.letters events
              | Error _ -> () ]

printfn
    $"longest requests with four heroes: {sizes |> List.map fst |> List.max} letters of state, {sizes |> List.map snd |> List.max} for the reviser"

let sections =
    [ "files", unread
      "own heroes", own
      "one library hero", alone
      "two to four", parties
      "later acts", marches ]

for name, found in sections do
    let counts = found |> List.countBy fst |> List.map (fun (kind, count) -> $"{kind} {count}")
    printfn $"""{name}: {if counts.IsEmpty then "none" else String.concat ", " counts}"""

File.WriteAllLines(
    report,
    [ for name, found in sections do
          for kind, text in found do
              if text <> "" then
                  $"{name} | {kind} | {text}" ]
)
