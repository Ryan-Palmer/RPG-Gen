#load "load.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
open Load
let order (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("498 " + text)))
let rows =
    File.ReadAllLines ".run/told498/found.tsv" |> Array.toList |> List.map (_.Split('\t'))
    |> List.filter (fun row -> row[6] <> "-") |> List.sortBy (fun row -> order (String.Join("|", row)))
let packet, record = StringBuilder(), StringBuilder()
for index, row in List.indexed rows do
    let key = $"T{index + 1:D2}"
    let story = stories |> List.find (fun s -> s.Key = row[0])
    let told, came = int row[1], int row[6]
    let page n = story.Pages |> List.find (fun p -> p.Number = n)
    let shown =
        [ for n in came .. min (came + 3) (List.last story.Pages).Number -> $"[page {n}] The player writes: {(page n).Input}\n{(page n).Narration}" ] |> String.concat "\n\n"
    packet.Append($"## {key}\nPlace: {row[3]}\nClaim: {row[5]}\nTold by {row[2]} on page {told}: {row[4]}\n\n{shown}\n\n") |> ignore
    let before = worldAfter story (came - 1)
    let after = worldAfter story came
    // The world the arrival's writers saw: the pages before it, seen by the players.
    let pages = story.Pages |> List.filter (fun p -> p.Number < came)
    let seen = PlayersView.seen pages (page came).Input before
    let mark text = if PlayersView.namesHidden seen text then "[HIDDEN FROM NARRATOR] " else ""
    let kept =
        [ for n in told .. min (told + 1) (came - 1) do
            for event in (page n).Events do
                match event with
                | LoreAdded text -> $"p{n} lore: {mark text}{text}"
                | FactSet(k, v) -> $"p{n} fact: {mark (k + v)}{k} = {v}"
                | TagSet(target, tag) -> $"p{n} tag: %A{target} {tag}"
                | LocationCreated l -> $"p{n} place: {l.Name}: {l.Description}"
                | CharacterCreated c -> $"p{n} person: {c.Name}: {c.Description} at %A{c.Location}"
                | ItemCreated i -> $"p{n} item: {i.Name}: {i.Description} %A{i.Holder}"
                | QuestStarted q -> $"p{n} quest: {q.Title}: {q.Goal}"
                | QuestNoted(_, note) -> $"p{n} note: {note}"
                | _ -> ()
            for no in (page n).Rejected do $"p{n} REJECTED %A{no}" ]
    let here (world: World) = let l = world.Locations[world.PartyLocation] in $"{l.Name}: {l.Description} tags %A{Set.toList l.Tags}"
    let chronicled = story.Pages |> List.exists (fun p -> p.Number >= told && p.Number < came && p.Chronicle.IsSome)
    record.Append($"## {key} {row[0]} p{told}->p{came} | {row[3]} | {row[5]} | doubt {row[7]}\nHERE before: {here before}\nHERE after: {here after}\nother places: {String.Join(String([|';';' '|]), before.Locations.Values |> Seq.map _.Name)}\nsummary p{told}{(if chronicled then String([|' ';'(';'c';'h';'r';'o';'n';'i';'c';'l';'e';'d';')'|]) else String.Empty)}: {(page told).Summary}\n{String.Join(Environment.NewLine, kept)}\nARRIVAL beat: {(page came).Beat}\n\n") |> ignore
File.WriteAllText(".run/told498/judge.md", packet.ToString())
File.WriteAllText(".run/told498/record.md", record.ToString())
let rejected = stories |> List.collect _.Pages |> List.filter (fun p -> (p.Rejected @ (p.FirstRejected |> Option.defaultValue [])) |> List.exists (fun r -> (sprintf "%A" r).Contains "a place keeps its description"))
printfn "%d cases; %d pages of %d where a place's new description was refused" rows.Length rejected.Length (stories |> List.sumBy _.Pages.Length)
