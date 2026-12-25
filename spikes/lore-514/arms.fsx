/// #516: the cards of arms A, B and C from the answers of question.fsx, with what each small story hides left out. No model.
///   dotnet fsi arms.fsx <items.jsonl> <answers.jsonl> <wording> <least YES in both orders> <stories.json> <out.jsonl>
#load "cards.fsx"

open System.IO
open System.Text.Json
open Cards

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ items; answers; wording; least; stories; out ] ->
    let read (file: string) = File.ReadAllLines file |> List.ofArray |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
    let word (name: string) (node: JsonElement) = node.GetProperty(name).GetString() |> string

    // Wording 3 is asked the other way round: there a sure NO passes.
    let sure =
        read answers
        |> List.filter (fun answer -> answer.GetProperty("Wording").GetInt32() = int wording && answer.GetProperty("Answered").GetBoolean())
        |> List.filter (fun answer ->
            [ for yes in answer.GetProperty("Yes").EnumerateArray() -> if int wording = 3 then 1.0 - yes.GetDouble() else yes.GetDouble() ]
            |> List.forall (fun share -> share >= float least))
        |> List.map (fun answer -> word "Title" answer, word "Before" answer, word "Said" answer)
        |> Set.ofList

    let hides =
        [ for story in JsonDocument.Parse(File.ReadAllText stories).RootElement.EnumerateArray() ->
              word "Title" story, [ for truth in story.GetProperty("Truths").EnumerateArray() do for name in truth.GetProperty("Cast").EnumerateArray() -> string (name.GetString()) ] ]
        |> Map.ofList

    let all = read items

    File.WriteAllLines(
        out,
        [ for title in all |> List.map (word "Title") |> List.distinct do
              let names = hides.TryFind title |> Option.defaultValue []
              let mine arm = all |> List.filter (fun item -> word "Title" item = title && word "Arm" item = arm)
              let passes item = sure.Contains(title, word "Before" item, word "Said" item)

              for arm, passed in
                  [ "A", mine "C"
                    "B", mine "B" |> List.filter passes
                    "C", mine "C" |> List.filter passes ] do
                  // The entry's own bare name opens a card and tells nothing, but where the entry itself is hidden nothing goes.
                  let kept = if touches names title then [] else passed |> List.map (word "Said") |> List.filter (touches names >> not)
                  JsonSerializer.Serialize {| Title = title; Arm = arm; Said = kept; Card = card 55 kept; Story = names <> [] |} ]
    )
| _ -> printfn "<items.jsonl> <answers.jsonl> <wording> <least YES> <stories.json> <out.jsonl>"
