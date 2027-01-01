/// Saved pages on which the player's words go somewhere and the log stayed (PagePlace.goal). No model.
/// Needs the code of commit d9b12106c (PagePlace, PagePlaceStep): the question is parked and its code is not in the app.
///   dotnet fsi spikes/page-place-2/goes.fsx <evening folders root | runs folder | whole> <out.tsv, holds story text: keep it in .run>
#load "items.fsx"
open System
open System.IO
open RPGGen.Core
open Items
let root, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let all = items root (fun _ -> true) |> Seq.cache
let rows =
    all |> Seq.choose (fun item ->
        PagePlace.goal item.Pages |> Option.map (fun goal ->
            let last = List.last item.Pages
            let listed = PagePlace.choices item.Pages
            let moves = PagePlace.moves item.Pages goal
            String.concat "\t"
                [ item.Key; Id.location item.After.PartyLocation; Id.location goal
                  (if List.contains (PagePlace.At goal) listed then "offered" else "not-offered")
                  (if moves.IsEmpty then "barred" else "free")
                  clean last.Input; clean last.Narration ]))
    |> Array.ofSeq
File.WriteAllLines(out, rows)
printfn "%d pages, the words go and the log stayed on %d" (Seq.length all) rows.Length
