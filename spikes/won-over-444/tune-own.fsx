// #444, the day limit: a third wording for the old line alone: does it press the person about themself?
//   dotnet fsi <folder>/tune-own.fsx <pairs.jsonl> <out.jsonl>     (Gemma, through gpu.sh)
#load "refs.fsx"
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
let engine = Shared.create (new HttpClient()) Llm.defaults
// As in NotebookPrompts, where it is private.
let yesNo (question: string) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let words = System.String.Join(", ", order)
    String.concat "\n" (question :: (order |> List.map (fun word -> $"{word}: {options[word]}")) @ [ $"Answer with one word: {words}." ])
let rule = "You help run a D&D 5e storybook game. You read two lines that the player wrote to the same person on one day, and say whether the second asks again for what the first had already asked them to tell."
let again (name: string) (first: string) (second: string) (order: string list) =
    $"The first line: {first}\nThe second line: {second}\n"
    + yesNo
        $"Did the first line already ask {name} to tell what the second line asks for?"
        $"the first line asked or pressed {name} to tell something, and the second line is after the same thing, in the same or in other words"
        $"the first line asked {name} to tell nothing: it offered peace, threatened, haggled, begged, warned or gave an order; or it asked about something else"
        order
let toldRule = "You help run a D&D 5e storybook game. You read one line that the player wrote, and say whether it asks a person to tell something."
let toTell (name: string) (first: string) (order: string list) =
    $"The player wrote: {first}\n"
    + yesNo
        $"Does this line ask or press {name} to tell or explain something?"
        $"it wants an answer from {name}: who, what, why or where, or the truth"
        $"it wants no answer: it offers peace, tells {name} to do something, haggles, asks for a thing or a favour, warns or says goodbye"
        order
let ownRule = "You help run a D&D 5e storybook game. You read one line that the player wrote to a person, and say whether it presses that person to open up about themself."
let own (name: string) (first: string) (order: string list) =
    $"The player wrote to {name}: {first}\n"
    + yesNo
        $"Does this line press {name} to open up about themself?"
        $"it asks after what {name} did, does, owns, wants, fears or keeps to themself, or why; or it says that something is wrong with them and wants to hear it"
        $"it asks for a thing, a favour, a price, the way or news of others; or it offers peace, threatens a fight, tells {name} to give up or leave, warns, flatters, says sorry or goodbye"
        order
let rows =
    [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do
        use document = JsonDocument.Parse line
        let field (name: string) = document.RootElement.GetProperty(name).GetString() |> string
        {| Id = field "id"
           Own =
            [ for order in QuestionPrompts.yesNoOrders ->
                (Shared.askSecretOdds engine "sameaskcheck" ownRule (own (field "name") (field "first") order) [ "YES"; "NO" ] CancellationToken.None).Result
                |> fst |> Option.bind (Map.tryFind "YES") |> Option.defaultValue -1.0 |> fun share -> System.Math.Round(share, 2) ] |} ]
File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map Json.serialize)
