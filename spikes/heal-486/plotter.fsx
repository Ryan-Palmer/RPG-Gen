// #486, no model: 60 clues that the plotter wrote (the secret is no beat's lead) for a person or a thing, not the party's own gear, one a story,
// drawn by hash from the saved eval stories; as plans.md, for the same two readers.
//   bash spikes/heal-486/run.sh .run/heal-build plotter.fsx <out folder>
open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore
let order (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("plotter-486" + text)))

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> not story.IsEmpty && story.Head.Number = 0 && story.Length > 6)
    |> Array.sortByDescending _.Length
    |> Array.distinctBy (fun story -> story |> List.truncate 3 |> List.map _.Narration)

/// Each held clue in the first world that has it: whose, and whether it is the party's own.
let heldIn (story: Page list) =
    let worlds = Pacing.worldsOf story
    let leads = worlds |> List.collect (fun world -> world.Arc |> Option.map (fun arc -> arc.Beats |> List.map _.Lead) |> Option.defaultValue []) |> Set.ofList

    [ for world in worlds do
          for secret in world.Notebook.Secrets do
              if not (leads.Contains secret.Truth) then
                  for clue in secret.Clues do
                      let own =
                          match clue.Site with
                          | OnThing id ->
                              World.tryItem id world
                              |> Option.bind (fun item -> Notebook.outermost world Set.empty item.Holder)
                              |> Option.exists (function
                                  | HeldBy who -> List.contains who world.Party
                                  | _ -> false)
                          | WithPerson id -> List.contains id world.Party
                          | _ -> false

                      if clue.Site.IsWithPerson || clue.Site.IsOnThing then
                          clue.Text, (world.Bible.Title, Healing.siteName world clue.Site, clue.Site.IsWithPerson, secret.Truth, own) ]
    |> List.distinctBy fst

let all = stories |> Array.Parallel.map heldIn
printfn "%d stories; plotter's held clues by (person, the party's own): %A" stories.Length (all |> Seq.concat |> Seq.countBy (fun (_, (_, _, person, _, own)) -> person, own) |> List.ofSeq)

let drawn =
    all
    |> Array.choose (List.filter (fun (_, (_, _, _, _, own)) -> not own) >> List.sortBy (fst >> order) >> List.tryHead)
    |> Array.distinctBy fst
    |> Array.sortBy (fst >> order)

printfn "%d stories have one to draw" drawn.Length
let drawn' = drawn |> Array.truncate 60

let write (name: string) (lines: string list) = File.WriteAllLines(Path.Combine(out, name), lines)

write
    "plans.md"
    [ for index, (text, (_, holder, person, secret, _)) in Array.indexed drawn' do
          let what = if person then "a person, or people" else "a thing"
          yield $"## {index + 1}\n"
          yield $"- Holder: {holder} ({what})"
          yield $"- The clue: {text}"
          yield $"- It points to: {secret}\n" ]

write
    "key.txt"
    [ for index, (_, (title, holder, person, _, _)) in Array.indexed drawn' do
          let what = if person then "person" else "thing"
          $"{index + 1}\t{what}\t{title}\t{holder}" ]
