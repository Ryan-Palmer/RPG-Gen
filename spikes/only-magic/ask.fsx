// The no-magic question of an act's wording, and two wordings of a second question about the player's own line
// (docs/design/only-magic.md). Build first. Gemma, through gpu.sh.
//   dotnet fsi spikes/only-magic/ask.fsx <set.jsonl> <full path of out.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let rule = QuestionPrompts.noMagicRule Samples.compass.Bible.Magic

/// The second wording: the player's line, and whose part of it is asked about.
let named (line: string) (hero: string) (order: string list) =
    let options =
        Map
            [ "YES", "a person could do it without magic, even if it is hard or might fail"
              "NO", "only magic could do it" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {line}"
          yield $"Can {hero} do what {hero} does there without magic?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// A third wording: says what a NO is, and counts an attempt at magic as magic.
let meant (line: string) (hero: string) (order: string list) =
    let options =
        Map
            [ "YES", "only what a person does with body, wits and gear, however hard or unlikely"
              "NO", $"{hero} uses or tries magic or a power, or does what no person can" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {line}"
          yield $"Is all that {hero} does there possible without magic?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

let ask (question: string list -> string) =
    (Shared.askClosed engine "magiccheck" rule Mundane.words (fun _ -> true) question QuestionPrompts.yesNoOrders CancellationToken.None)
        .Result
    |> List.map fst

File.WriteAllText(fsi.CommandLineArgs[2], "")

for text in File.ReadAllLines fsi.CommandLineArgs[1] do
    let row = JsonDocument.Parse(text).RootElement
    let get (name: string) = row.GetProperty(name).GetString()
    let input, intent = get "Input", get "Intent"

    let hero =
        match row.TryGetProperty "Hero" with
        | true, found -> found.GetString()
        | _ ->
            let first = intent.Split(' ')[0]
            if Char.IsUpper first[0] then first else input.Split(' ')[0]

    let act = ask (QuestionPrompts.noMagicQuestion intent)
    let whole = ask (QuestionPrompts.noMagicQuestion input)
    let asHero = ask (named input hero)
    let asMeant = ask (meant input hero)

    let verdict = Mundane.needsMagic

    File.AppendAllText(
        fsi.CommandLineArgs[2],
        JsonSerializer.Serialize
            {| Id = get "Id"
               Kind = get "Kind"
               Act = verdict act
               Whole = verdict whole
               Named = verdict asHero
               Meant = verdict asMeant
               Odds = sprintf "%A | %A | %A | %A" act whole asHero asMeant |}
        + "\n"
    )

let results =
    [ for text in File.ReadAllLines fsi.CommandLineArgs[2] -> JsonDocument.Parse(text).RootElement ]

for kind, group in results |> List.groupBy _.GetProperty("Kind").GetString() do
    let count (names: string list) =
        group
        |> List.filter (fun row -> names |> List.forall (fun name -> row.GetProperty(name: string).GetBoolean()))
        |> List.length

    let act = count [ "Act" ]
    let whole = count [ "Act"; "Whole" ]
    let asHero = count [ "Act"; "Named" ]
    let asMeant = count [ "Act"; "Meant" ]
    printfn "%s of %d: refused by the act %d; and the whole line %d; and the named line %d; and the meant line %d" kind group.Length act whole asHero asMeant
