// #499's test: unread lost looks at a named thing, in a fixed order, writings first. No model.
//   dotnet fsi set.fsx     (writes set-all.tsv; set.tsv has its writings twice and its first 20 others whose dice lose the look again)
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
let leftOut = [ "395"; "400"; "398"; "hunt"; "exploit"; "soak" ]
let writing = set [ "ledger"; "note"; "book"; "scroll"; "manifest"; "parchment"; "letter"; "map"; "journal"; "paper"; "document"; "page"; "scrap"; "logbook"; "chart"; "blueprint"; "diary"; "inscription"; "tablet"; "log"; "fragment" ]
let sha (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("499 test " + text)))
let column file index = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, file)) |> Array.map (fun line -> (line.TrimEnd('\r').Split '\t')[index])
let read = Array.append (column "key.tsv" 4) (column "named-key.tsv" 3) |> Set.ofArray
let looks =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
        // Runs since both writers read the last page (#393), up to the evening of 27 December.
        if String.CompareOrdinal(run, "20261225-0230") >= 0 && leftOut |> List.forall (run.Contains >> not) then
            for turn in Saved.turns (run, story) do
                if turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace turn.Page.Input) then
                    for action in turn.Page.Actions do
                        match action.Kind with
                        | Check(_, SkillCheck(Perception | Investigation), _, _, _) when Denials.failedLook turn.Before.Party action.Actor turn.Page.Rolls ->
                            let world = turn.Before
                            let intent = Objects.words action.Intent
                            let things =
                                [ for item in world.Items.Values do
                                    let isNear = match item.Holder with InLocation place -> place = world.PartyLocation | HeldBy id -> List.contains id world.Party | _ -> false
                                    let head = Objects.headWords item.Name
                                    let isTold () = turn.Earlier |> List.exists (fun page -> not (Set.intersect head (Objects.words page.Narration)).IsEmpty)
                                    if isNear && not (item.Tags.Contains "destroyed") && not (Set.intersect head intent).IsEmpty && isTold () then item.Name ]
                            if not things.IsEmpty then $"{turn.Run}|{turn.Story}|{turn.Page.Number}", turn.Page.Input, action.Intent, things
                        | _ -> () ]
let readLines = looks |> List.filter (fun (key, _, _, _) -> read.Contains key) |> List.collect (fun (_, input, intent, _) -> [ input; intent ]) |> Set.ofList
let unread =
    looks
    |> List.filter (fun (key, input, intent, _) -> not (read.Contains key) && not (readLines.Contains input) && not (readLines.Contains intent))
    |> List.sortBy (fun (key, _, intent, _) -> sha (key + intent))
    |> List.distinctBy (fun (_, input, _, _) -> input)
    |> List.distinctBy (fun (_, _, intent, _) -> intent)
let isWritten (_, _, _, things: string list) = things |> List.exists (fun name -> not (Set.intersect (Objects.words name) writing).IsEmpty)
let writings, others = unread |> List.partition isWritten
printfn $"lost looks at a named thing {looks.Length}; unread different lines {unread.Length}: writings {writings.Length}, others {others.Length}"
File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "set-all.tsv"),
    [ for kind, rows in [ "writing", writings; "other", others ] do
        for key, _, _, things in rows -> String.Join('\t', "499", kind, key.Replace('|', '\t'), String.concat "; " things) ])
