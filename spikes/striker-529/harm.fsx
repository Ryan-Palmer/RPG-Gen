// #529, no model: outside a fight, every hurt to a hero in saved stories: who did it by the op's own words, and what they are to the party
// when the page ends. Each different page once. Usage, after a build: dotnet fsi harm.fsx <runs folder> <copy of stories> <out.jsonl>
// The output holds players' words: keep it in the ignored .run folder.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs

let stories =
    [ for run in Directory.GetDirectories args[1] |> Array.sort do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              match Images.readSet path with
              | Error _ -> ()
              | Ok stories ->
                  for story, seed, pages in stories do
                      string (Path.GetFileName run), $"{story}/{seed}", pages
      for story in Directory.GetDirectories args[2] do
          match Store.load (Store.StoriesRoot args[2]) (string (Path.GetFileName story)) with
          | Ok loaded -> "PLAY", string (Path.GetFileName story), loaded.Pages
          | Error _ -> () ]

let rows =
    [ for run, story, pages in stories do
          let pages = List.toArray pages

          for index in 1 .. pages.Length - 1 do
              if pages[index].Round.IsNone then
                  let hurts = pages[index].Events |> List.choose (function Damaged(who, amount, _, reason, _) -> Some(who, amount, reason) | _ -> None)
                  let struck = pages[index].Rolls |> List.choose (function Attacked(attacker, target, _, _, _, _, _, _) -> Some(attacker, target) | _ -> None)

                  if not (hurts.IsEmpty && struck.IsEmpty) then
                      (pages[index - 1].Narration, pages[index].Input, pages[index].Narration), (run, story, pages, index, hurts, struck) ]
    |> List.distinctBy fst
    |> List.map snd

let lines =
    [ for run, story, pages, index, hurts, struck in rows do
          let before = Evolve.ofPages (Array.toList pages[.. index - 1])

          if before.Combat.IsNone then
              let after = Evolve.ofPages (Array.toList pages[..index])
              let page = pages[index]
              let isParty id = List.contains id after.Party
              let near = after.Characters.Values |> Seq.filter (fun who -> not (isParty who.Id) && who.Life <> Dead && who.Location = after.PartyLocation) |> Seq.toList
              let look (who: Character) = $"{who.Name} [{who.Concept}; {who.Attitude}]"

              for who, amount, reason in hurts do
                  if isParty who then
                      let doers = near |> List.filter (fun one -> Cues.namesSomeone one.Name (Id.character one.Id) reason)

                      dict
                          [ "run", box run
                            "story", box story
                            "page", box page.Number
                            "who", box after.Characters[who].Name
                            "amount", box amount
                            "reason", box reason
                            "doers", box (doers |> List.map look |> String.concat "; ")
                            "calm", box (not doers.IsEmpty && doers |> List.forall (fun one -> one.Attitude <> Hostile))
                            "near", box (near |> List.map look |> String.concat "; ")
                            "began", box (page.Events |> List.exists _.IsFightBegan)
                            "npcBlows", box (struck |> List.filter (fst >> isParty >> not) |> List.length)
                            "input", box page.Input
                            "text", box page.Narration ]
                      |> JsonSerializer.Serialize ]

File.WriteAllLines(args[3], lines)
printfn "%d stories, %d different pages with a hurt or a blow, %d hurts to a hero outside a fight" stories.Length rows.Length lines.Length
