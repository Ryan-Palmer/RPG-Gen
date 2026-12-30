// #613 on Gemma, through gpu.sh: three wordings of the question whether a hero hits a foe with the body to hurt them.
//   dotnet fsi spikes/kicks-613/words.fsx <in.tsv> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let source, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

let words = [ "BODY"; "OTHER" ]

let wordings =
    [ (fun hero ->
        $"What does {hero} do with their own body?",
        $"{hero} hits, kicks, bites, slaps or butts a foe, to hurt them",
        $"{hero} trips, shoves, tackles, throws, grabs, holds or disarms a foe, or hits a thing, kicks something at them, pushes past, uses a weapon or does something else")
      (fun hero ->
        $"What does {hero}'s own act do, if it works?",
        $"a plain blow: a part of {hero}'s body lands on the foe's body, and it hurts",
        $"anything else: the foe is tripped, sent back, thrown, held, blinded or disarmed, a thing is struck or kicked, or {hero} uses a weapon")
      (fun hero ->
        $"Is {hero}'s own act a plain blow with the body?",
        $"yes, {hero} punches, kicks, knees, butts, bites, slaps or stamps on a foe, on any part of the foe",
        $"no, the act is meant to bring the foe down, move, hold, blind or disarm them, or it lands on a thing (a blade, a strap, a post, dirt), or it is made with a weapon or a shield") ]

let question (wording: string -> string * string * string) (input: string) (hero: string) (order: string list) =
    let asked, body, other = wording hero
    let options = Map [ "BODY", body; "OTHER", other ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"If the player writes I or my, that is {hero}. The others' acts do not count."
          yield asked
          for word in order do yield $"{word}: {options[word]}"
          yield $"""Answer with one word: {String.concat " or " order}.""" ]
    )

let run index (line: string) =
    let cells = line.TrimEnd('\r').Split '\t'
    let hero = $"{Char.ToUpper cells[1].[0]}{cells[1].[1..]}"

    let share (odds: Map<string, float> option) =
        odds |> Option.map (Map.tryFind "BODY" >> Option.defaultValue 0.0 >> sprintf "%.2f") |> Option.defaultValue "-"

    let odds =
        [ for wording in wordings do
              let answers = (Shared.askClosed engine "blowkind" QuestionPrompts.fistRule words Shared.everyOrder (question wording cells[2] hero) [ words; List.rev words ] ct).Result
              String.Join(' ', answers |> List.map (fst >> share)) ]

    File.AppendAllText(out, String.Join('\t', string (index + 1) :: cells[0] :: odds) + "\n")

File.Delete out
let rows = File.ReadAllLines source |> Array.filter (String.IsNullOrWhiteSpace >> not)

if fsi.CommandLineArgs.Length <= 3 then
    rows |> Array.iteri run
    printfn $"{rows.Length} rows, {clock.Elapsed.TotalMinutes:F2} minutes"
else
    printfn "%s" (question wordings[0] "A line." "Hilde" words)
