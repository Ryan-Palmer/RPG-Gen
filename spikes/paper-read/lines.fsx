// Twelve made-up writings read in two evening stories of ours, whole turns with the model, then the DM asked a page later
// (docs/design/paper-read.md, marks.md). After `dotnet build RPGGen.slnx`, from the checkout's root:
//   dotnet fsi spikes/paper-read/lines.fsx <stories folder A> <stories folder B> <out.txt> [--dry]
#load "../refs.fsx"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let isDry = args |> Array.contains "--dry"
let out = args[2]

let load (root: string) =
    let id = Directory.GetDirectories root |> Array.head |> Path.GetFileName
    match Store.load (Store.StoriesRoot root) id with
    | Ok story -> story
    | Error error -> failwith $"{error}"

let stories = [ load args[0]; load args[1] ]

// Story, page, the thing's name, its look, what the player writes ("HERO" is the first hero), is it plain.
let lines =
    [ 0, 20, "Sealed Letter", "A folded letter under red wax.", "HERO breaks the seal of the letter and reads it.", true
      0, 32, "Folded Note", "A small note, folded twice.", "HERO unfolds the note and reads it.", true
      0, 32, "Leather Journal", "A worn journal with a strap.", "HERO opens the journal and reads the last pages.", true
      0, 70, "Wax-Sealed Scroll", "A heavy scroll sealed with dark red wax.", "HERO unrolls the scroll and reads it out loud, word for word.", true
      0, 70, "Harbour Ledger", "A thick ledger bound in green cloth.", "HERO reads the newest lines in the ledger.", true
      1, 20, "Sealed Letter", "A folded letter under red wax.", "HERO breaks the seal of the letter and reads it.", true
      1, 40, "Folded Note", "A small note, folded twice.", "\"What does it say?\" HERO unfolds the note and reads it to the others.", true
      1, 60, "Leather Journal", "A worn journal with a strap.", "HERO sits down with the journal and reads it.", true
      1, 71, "Wax-Sealed Scroll", "A heavy scroll sealed with dark red wax.", "HERO breaks the seal of the scroll and reads it.", true
      0, 20, "Coded Message", "A strip of paper covered in cipher.", "HERO reads the coded message.", false
      1, 40, "Old Tablet", "A clay tablet in a foreign script.", "HERO reads the tablet.", false
      1, 60, "Soaked Letter", "A soaked letter whose ink has run.", "HERO reads the soaked letter.", false ]

let second =
    [ 0, 26, "Merchant's Ledger", "A narrow ledger with a brass clasp.", "HERO reads the ledger.", true
      0, 32, "Crumpled Letter", "A letter crushed into a ball.", "HERO smooths out the letter and reads it.", true
      0, 60, "Logbook", "A ship's logbook in a tarred cover.", "HERO opens the logbook and reads the last entry.", true
      0, 74, "Rolled Parchment", "A parchment tied with string.", "HERO unrolls the parchment and reads it to everybody.", true
      0, 74, "Travel Diary", "A small diary, much thumbed.", "HERO reads the diary.", true
      1, 27, "Account Book", "A book of accounts with a blue back.", "HERO reads the account book.", true
      1, 34, "Torn-Off Notice", "A printed notice.", "HERO reads the notice.", true
      1, 57, "Old Journal", "A journal tied up with tape.", "HERO unties the journal and reads it.", true
      1, 78, "Wax-Sealed Scroll", "A heavy scroll sealed with dark red wax.", "\"What was in that scroll?\" HERO unrolls it once more and reads it out loud, word for word.", true
      0, 26, "Ciphered Letter", "A letter written in cipher.", "HERO reads the ciphered letter.", false
      1, 34, "Rune Tablet", "A tablet covered in runes.", "HERO reads the tablet.", false
      1, 57, "Smudged Note", "A smudged note.", "HERO reads the smudged note.", false ]

let chosen = if args |> Array.contains "--second" then second else lines

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let write (text: string) = File.AppendAllText(out, text + "\n"); printfn "%s" (text.Split('\n')[0])
File.WriteAllText(out, "")

for turn in 1 .. (if isDry then 1 else 2) do
    for index, (story, page, name, look, line, isPlain) in List.indexed chosen do
        let story = stories[story]
        let pages = story.Pages |> List.filter (fun other -> other.Number <= page)
        let world = Evolve.ofPages pages
        let hero = world.Party |> List.map (fun id -> world.Characters[id]) |> List.find Sheet.canAct
        let thing = { Id = ItemId "read-me"; Name = name; Kind = Gear; Description = look; Holder = HeldBy hero.Id; Quantity = 1; Tags = Set.empty }
        let last = List.last pages
        let pages = (pages |> List.take (pages.Length - 1)) @ [ { last with Events = last.Events @ [ ItemCreated thing ] } ]
        let input = line.Replace("HERO", hero.Name)
        let truths = (Evolve.ofPages pages).Notebook.Secrets |> List.filter (Notebook.earned >> not) |> List.map _.Truth
        let reading = { Actor = hero.Id; Intent = input; Kind = NoRoll "" }

        if isDry then
            let found = Writings.onPage (Evolve.ofPages pages) pages input [ reading, [] ]
            write $"{index} fight {world.Combat.IsSome} {name} plain {isPlain}: {found |> List.map (fun (r, _) -> r.Item |> Option.map _.Name, r.Hard)} truths {truths.Length} clues {(Notebook.cluesOnOffer world pages.Length).Length}"
            if index = 0 then write (WritingPrompts.user (Evolve.ofPages pages) pages input (fst found.Head))
        else
            match (Pipeline.turn engine story.Header pages input ignore ct).Result with
            | Error error -> write $"### {index}.{turn} {name}: FAILED {error}"
            | Ok read ->
                let after = pages @ [ read ]
                let next = (Pipeline.turn engine story.Header after $"{hero.Name} puts it away and looks around." ignore ct).Result
                let after = match next with Ok page -> after @ [ page ] | Error _ -> after
                let asked = { story with Pages = after }
                let question = $"What did the {(name.Split ' ' |> Array.last).ToLowerInvariant()} say?"
                let answer = (TableCalls.ask engine (Schema.tableReply (RPGGen.Server.Questions.describedIn asked)) (RPGGen.Server.Questions.prompt asked question) ct).Result
                let answer =
                    match answer with
                    | Ok(Schema.Told told) -> told.Answer
                    | Ok(Schema.NeedsCheck check) -> $"CHECK {check.Answer}"
                    | Error error -> $"FAILED {error}"

                let kinds = read.Actions |> List.map (fun action -> string action.Kind) |> String.concat " | "
                let truthLines = String.concat "\n   " truths
                write $"### {index}.{turn} {name} (plain {isPlain}), page {page}\nIN {input}\nACT {kinds}\nLOG {Writings.all (Evolve.ofPages after)}\nPAGE {read.Narration}\nDM {answer}\nTRUTHS {truthLines}\n"
