// #362: do two builds fold every saved story to the same world, and read every slash command the same way? No model.
// Run it as run.sh does (SCRIPT=worlds). `--runs`: a list of run or story folders. One hash a part:
//   world     the world after the last page of each saved story
//   commands  every shape of command line at every tenth page and at every page of a fight: lines with two orders, quotes,
//             a keyword inside a name, self words, ids, half names, two orders for one member, and a downed or stunned hero
//   code      what holds for any story: the sample openings, the class kits and scores, the names of the skills
// `--show <key>` writes one part in full.
#load "../../.run/s362/refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open Microsoft.FSharp.Reflection
open RPGGen.Core
open RPGGen.Engine

let argument name =
    let args = fsi.CommandLineArgs
    args |> Array.tryFindIndex ((=) name) |> Option.map (fun at -> args[at + 1])

let out = argument "--out" |> Option.get
let shard, shards = (argument "--shard" |> Option.get).Split '/' |> fun parts -> int parts[0], int parts[1]
let show = argument "--show"
let short (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text)).Substring(0, 12)
let writer = new StreamWriter(Path.Combine(out, $"shard-{shard}.txt"))

let part (key: string) (work: unit -> string) =
    if show.IsNone || show = Some key then
        let text =
            try
                work ()
            with error ->
                "RAISED " + error.GetBaseException().Message

        writer.WriteLine $"{key}\t{short text}\t{text.Length}"

        if show = Some key then
            File.WriteAllText(Path.Combine(out, "show.txt"), text)

type Line = { Scenario: string; Seed: int; Page: Page }
/// How the side job stories are saved.
type Keyed = { Key: string; Repeat: int option; Page: Page }

let cases<'a> = FSharpType.GetUnionCases typeof<'a> |> Array.map (fun case -> FSharpValue.MakeUnion(case, [||]) :?> 'a) |> List.ofArray

let lines (world: World) =
    let people = world.Characters.Values |> Seq.truncate 6 |> List.ofSeq
    let party = world.Party |> List.choose world.Characters.TryFind
    let things = world.Items.Values |> Seq.truncate 6 |> List.ofSeq
    let lastWord (text: string) = text.Split ' ' |> Array.last
    let who = [ for person in people do yield! [ person.Name; Id.character person.Id; lastWord person.Name; "the " + person.Name.ToUpperInvariant() ] ] @ [ "nobody"; "" ] |> List.distinct
    let what = [ for item in things do yield! [ item.Name; Id.item item.Id; lastWord item.Name ] ] @ [ "an oil flask"; "moon" ] |> List.distinct
    let ways = [ for exit in Commands.exits world do yield! [ exit.Label; Id.location exit.To; lastWord exit.Label ] ] @ [ "north" ]
    let skills = [ "stealth"; "sleight of hand"; "SleightOfHand"; "animal"; "per"; "food"; "cooking" ]

    let single =
        [ yield! [ ""; "/"; "/ rest short"; "/REST Long"; "/rest"; "/rest  week"; "/dodge"; "/yield"; "/yield we  stop; now"; "/recruit"; "/go"; "//dodge"; "/dance"; "/say"; "look at it" ]
          for one in who do
              yield! [ $"/attack {one}"; $"/attack {one} with"; $"/recruit {one}"; $"/say {one}, \"wait; listen\""; $"/say {one} “hush"; $"/say \"{one}\"" ]
              for skill in skills do
                  yield! [ $"/recruit {one} with {skill}"; $"/check {skill} for {one}" ]
              for hero in party do
                  yield! [ $"/recruit {one} by {hero.Name}"; $"/recruit {one} with food by {hero.Name}"; $"/recruit {one} by nobody" ]
              for item in what do
                  yield! [ $"/attack {one} with {item}"; $"/give {item} to {one}"; $"/use {item} on {one}" ]
          for item in what do
              yield! [ $"/use {item}"; $"/give {item}"; $"/use {item} on moon" ]
              for self in [ "me"; "myself"; "herself"; "himself"; "themself"; "themselves"; "self"; "moon" ] do
                  $"/use {item} on {self}"
              for other in what do
                  $"/use {item} on {other}"
          for way in ways do
              yield! [ $"/go {way}"; $"/flee {way}" ]
          for skill in skills do
              $"/check {skill}" ]

    let first = people |> List.tryFind (fun person -> person.Kind = NonPlayer) |> Option.map _.Name |> Option.defaultValue "wolf"
    let orders = [ "/dodge"; $"/attack {first}"; "/yield"; "/rest short"; $"/say {first} \"wait; listen: now\""; "/nonsense"; "/check stealth" ]

    let several =
        [ for hero in party do
              for order in orders do
                  yield! [ $"{hero.Name}: {order}"; $"{Id.character hero.Id}:{order}" ]
                  for other in orders do
                      yield! [ $"{order}; {hero.Name}: {other}"; $"{hero.Name}: {order} ;; nobody: {other};" ]
          for way in ways do
              yield! [ $"/flee {way}; /dodge"; $"/flee {way};" ] ]

    single @ several

let commands (world: World) =
    let read (world: World) (line: string) =
        let asked = Commands.recruit world line

        match Commands.ofInput world line with
        | Some(Ok actions) -> $"{line} => %A{actions} %A{asked} | {Commands.said actions} | {Commands.roundSaid world actions}"
        | other -> $"{line} => %A{other} %A{asked}"

    // As the page left them, then with the first hero down, and with the first hero stunned.
    let change (alter: Character -> Character) =
        match world.Party with
        | first :: _ when world.Characters.ContainsKey first ->
            [ { world with Characters = world.Characters.Add(first, alter world.Characters[first]) } ]
        | _ -> []

    let hurt =
        change (fun hero -> { hero with Life = Down }) @ change (fun hero -> { hero with Life = Dead })

    // Things here whose names hold a keyword, and two that share a name.
    let named =
        let names = [ "Man with the Hat"; "Keeper on the Hill to Come"; "Wolf"; "Wolf" ]
        let items = [ "Lamp on a Pole"; "Bow with Bells"; "Rope to Heaven"; "Rope" ]
        let strangers = world.Characters.Values |> Seq.filter (fun person -> person.Kind = NonPlayer) |> Seq.truncate 4 |> List.ofSeq
        let things = world.Items.Values |> Seq.truncate 4 |> List.ofSeq

        { world with
            Characters = List.zip strangers (List.truncate strangers.Length names) |> List.fold (fun all (person, name) -> Map.add person.Id { person with Name = name; Location = world.PartyLocation } all) world.Characters
            Items = List.zip things (List.truncate things.Length items) |> List.fold (fun all (item, name) -> Map.add item.Id { item with Name = name } all) world.Items }

    [ for world in world :: named :: hurt do
          Json.serialize (Commands.completions world)
          for line in lines world do
              read world line ]
    |> String.concat "\n"

if shard = 0 then
    part "code/openings" (fun () -> Json.serialize [ Samples.openings; Samples.ready; Samples.scenarioOpenings; Map [ "lone", Samples.lone ] ])
    part "code/setup" (fun () -> [ for spec in Samples.scenarioOpenings.Values -> $"%A{Setup.opening spec |> Result.map (List.map Json.serialize)}" ] |> String.concat "\n")
    part "code/skirmish" (fun () -> $"%A{Setup.opening Samples.compass |> Result.map (fun events -> events.Length)} %A{Samples.skirmishSetup}")
    part "code/skills" (fun () -> cases<Skill> |> List.map Commands.skillName |> String.concat ",")
    part "code/classes" (fun () ->
        [ for data in Srd.classes do
              $"{data.Key} %A{Creation.suggested data.Key} %A{Creation.kit data.Key}"
              for ability in cases<Ability> do
                  $"%A{Creation.suggested data.Key |> Option.map (Creation.increase ability 2)}" ]
        |> String.concat "\n")
    part "code/names" (fun () -> [ []; [ "a" ]; [ "a"; "b" ]; [ "a"; "b"; "c" ] ] |> List.map Names.joinAnd |> String.concat "|")

let mutable at = 0

for run in File.ReadAllLines((argument "--runs").Value) do
    let stories =
        try
            if File.Exists(Path.Combine(run, "story.json")) then
                match Store.loadWith ignore (Store.StoriesRoot(Path.GetDirectoryName run)) (Path.GetFileName run) with
                | Ok story -> [ "story", story.Pages ]
                | Error _ -> []
            else
                File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
                |> Array.choose (fun line ->
                    match Json.deserialize<Line> line, Json.deserialize<Keyed> line with
                    | Ok line, _ -> Some($"{line.Scenario}-s{line.Seed}", line.Page)
                    | _, Ok line -> Some($"{line.Key}-r{line.Repeat}", line.Page)
                    | _ -> None)
                |> Array.groupBy fst
                |> Array.map (fun (story, lines) -> story, lines |> Array.map snd |> List.ofArray)
                |> List.ofArray
        with _ ->
            []

    for story, pages in stories do
        at <- at + 1

        if at % shards = shard && not pages.IsEmpty then
            let key = $"{Path.GetFileName run}/{story}"
            part $"{key}/world" (fun () -> Json.serialize (Evolve.ofPages pages))

            for index in 0 .. pages.Length - 1 do
                let world = lazy (Evolve.ofPages (List.take (index + 1) pages))

                if index % 10 = 1 || (index % 3 = 0 && world.Value.Combat.IsSome) then
                    part $"{key}/{index}/commands" (fun () -> commands world.Value)

        writer.Flush()

writer.Close()
