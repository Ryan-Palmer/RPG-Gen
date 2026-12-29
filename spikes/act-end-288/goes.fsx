/// #288: every typed turn that names a place a way was told to, with a going word, while the party was elsewhere: what
/// the code of today does with it, what was asked for and refused, and how far the place is. From saved pages; no model.
/// dotnet fsi spikes/act-end-288/goes.fsx <out.tsv> <run folder> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let private out = fsi.CommandLineArgs[1]

let private going =
    Regex(@"(?i)\b(follows?|heads?|go(es)?|returns?|walks?|sets? out|makes? for|travels?|back to|towards?)\b")

let private bare (name: string) = Regex.Replace(name, "^(?i)(the|a) ", "")

let private oneLine (text: string) = text.Replace('\n', ' ').Replace('\t', ' ')

/// The candidate, code alone: a sentence that begins with the party (or one hero when no other is named) and, at its
/// start or after "and", has a verb of going that leads to the place; or a bare order to go there.
let private candidate (heroes: string list) (others: string list) (place: string) (words: string) =
    // A longer place name that holds this one ("... Quay") is another place: the longest name wins.
    let words =
        others
        |> List.filter (fun other ->
            (bare other).Length > (bare place).Length
            && (bare other).Contains(bare place, StringComparison.OrdinalIgnoreCase))
        |> List.fold
            (fun (text: string) other -> Regex.Replace(text, $"(?i){Regex.Escape(bare other)}", "elsewhere"))
            words

    let names = heroes |> List.map Regex.Escape |> String.concat "|"
    let all = $"(?:we|they|the party|let us|let's|(?:{names})(?:(?:,| and) (?:{names}))+)"
    let single = $"(?:{names})"

    let named = heroes |> List.filter (fun hero -> Regex.IsMatch(words, $@"(?i)\b{Regex.Escape hero}\b"))

    let subject = if named.Length <= 1 then $"(?:{all}|{single})" else all

    let verb = @"(?:go|head|walk|return|follow|travel|set out|set off|run|rush|move|continue)(?:s|es)?"

    let lead =
        @"(?:(?:decide|decides|begin|begins|prepare|prepares) to )?(?:\w+ly )?(?:(?:turn|turns) back and )?"

    let going =
        $@"{lead}{verb}\b(?:(?!\b(?:look|looks|see|ask|asks|if|whether|not)\b)[^.;?!]){{0,90}}?\b(?:to|toward|towards|into|for) (?:the )?{Regex.Escape(bare place)}\b"

    words.Split([| '.'; '!' |], StringSplitOptions.RemoveEmptyEntries)
    |> Array.exists (fun sentence ->
        let sentence = sentence.Trim()

        not (sentence.EndsWith "?")
        && (Regex.IsMatch(sentence, $@"(?i)^{going}")
            || Regex.IsMatch(
                sentence,
                $@"(?i)^{subject} (?:(?:(?!\b(?:not|if|before|ask|asks)\b)[^;?])*?(?:, | and )(?:then )?)?{going}"
            )))

let private read (label: string) (story: StoryJudge.Story) =
    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    let told =
        [ 1 .. pages.Length - 1 ]
        |> List.collect (fun page ->
            Evolve.pageEvents pages[page]
            |> List.choose (function
                | WayFound(key, _, _) ->
                    worlds[page].Arc
                    |> Option.bind (fun arc ->
                        StoryArc.tryBeat key arc
                        |> Option.bind (StoryArc.placeOf arc)
                        |> Option.map (fun place -> page, place))
                | _ -> None))

    [ for number in 1 .. pages.Length - 1 do
          let before, after = worlds[number - 1], worlds[number]
          let words = pages[number].Input

          let waysTo =
              told
              |> List.filter (fun (page, place) -> page < number && place <> before.PartyLocation)
              |> List.map snd
              |> List.distinct

          let named =
              waysTo
              |> List.tryFind (fun place ->
                  words.Contains(bare (World.placeName before place), StringComparison.OrdinalIgnoreCase))

          let button = words.StartsWith "We go to " || words.StartsWith "We go back to "

          let heroes =
              before.Party
              |> List.choose (fun id -> World.tryCharacter id before)
              |> List.map (fun hero -> hero.Name.Split(' ')[0])

          let others = before.Locations.Values |> Seq.map (fun place -> place.Name) |> List.ofSeq

          let fires =
              match named with
              | Some place -> candidate heroes others (World.placeName before place) words
              | None -> false

          // Every typed turn after a told way: the labels' pool (a named place and a going word), and any other fire.
          if not waysTo.IsEmpty && not button then
              match named with
              | Some place when going.IsMatch words || fires ->
                  let name = World.placeName before place

                  let fate =
                      if after.PartyLocation = place then "moved there"
                      elif after.PartyLocation <> before.PartyLocation then "moved elsewhere"
                      else "did not move"

                  let moves (ops: Op seq) =
                      ops
                      |> Seq.choose (function
                          | MoveParty toward -> Some $"MoveParty {World.placeName after toward}"
                          | MoveCharacter(who, toward) -> Some $"MoveCharacter {Id.character who}"
                          | CreateLocation spec -> Some $"CreateLocation {spec.Name} enter={spec.PartyEntersNow}"
                          | _ -> None)
                      |> String.concat "; "

                  let refused =
                      pages[number].Rejected
                      |> List.filter (fun rejection ->
                          match rejection.Op with
                          | MoveParty _
                          | MoveCharacter _
                          | CreateLocation _ -> true
                          | _ -> false)
                      |> List.map (fun rejection -> String.concat ", " rejection.Errors)
                      |> String.concat " / "

                  let checks =
                      pages[number].Actions
                      |> List.map (fun action ->
                          match action.Kind with
                          | Check _ -> "Check"
                          | Contest _ -> "Contest"
                          | NoRoll _ -> "NoRoll"
                          | Impossible _ -> "Impossible"
                          | Attack _ -> "Attack"
                          | _ -> "other")
                      |> String.concat ","

                  let lost =
                      pages[number].Rolls
                      |> List.exists (function
                          | Checked(_, _, _, _, won) -> not won
                          | _ -> false)

                  let near = Road.isNear (List.ofArray pages[0 .. number - 1]) before place
                  let fight = before.Combat.IsSome || pages[number].Round.IsSome
                  let plain = PartyMove.setOutFor before words

                  let heroes =
                      before.Party
                      |> List.choose (fun id -> World.tryCharacter id before)
                      |> List.map (fun hero -> hero.Name.Split(' ')[0])

                  yield
                      String.concat
                          "\t"
                          [ $"{label}/{story.Scenario}-s{story.Seed}"
                            string number
                            fate
                            name
                            $"near={near}"
                            $"fight={fight}"
                            $"lost={lost}"
                            checks
                            moves pages[number].Requested
                            refused
                            $"plain={plain.IsSome}"
                            $"rule={fires}"
                            oneLine words
                            $"pool={going.IsMatch words}"
                            String.concat
                                ","
                                (pages[number].Rolls
                                 |> List.choose (function
                                     | Checked(_, check, _, _, won) ->
                                         let skill =
                                             match check with
                                             | SkillCheck skill -> $"{skill}"
                                             | AbilityCheck ability
                                             | SavingThrow ability -> $"{ability}"

                                         Some $"{skill}:{won}"
                                     | _ -> None)) ]
              | _ -> () ]

let private rows =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              if story.Pages.Length >= 20 then
                  yield! read (Path.GetFileName(folder).Substring 16) story ]

File.WriteAllLines(out, rows)
printfn $"turns {rows.Length}"

// Against the labels (go: the party sets out; one: one hero goes and another does something else; stay: no going).
let private labels =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "goes-labels.tsv"))
    |> Array.map (fun line ->
        let cells = line.Split '\t'
        (cells[0], cells[1]), cells[2])
    |> Map.ofArray

let private judged =
    rows
    |> List.choose (fun row ->
        let cells = row.Split '\t'
        labels.TryFind((cells[0], cells[1])) |> Option.map (fun label -> label, cells))
    // A story that repeats one line counts once.
    |> List.distinctBy (fun (_, cells) -> cells[0], cells[12])

printfn
    "label | turns | the rule moves | of those it does not: fight, far, move refused, a roll lost, nothing against it"

for label, group in judged |> List.groupBy fst do
    let moved, kept = group |> List.partition (fun (_, cells) -> cells[11] = "rule=True")

    let cause (cells: string array) =
        if cells[5] = "fight=True" then 0
        elif cells[4] = "near=False" then 1
        elif cells[9] <> "" then 2
        elif cells[6] = "lost=True" then 3
        else 4

    let causes =
        [ 0..4 ] |> List.map (fun number -> kept |> List.filter (snd >> cause >> (=) number) |> List.length)

    let far = moved |> List.filter (fun (_, cells) -> cells[4] = "near=False") |> List.length
    printfn $"{label} | {group.Length} | {moved.Length} ({far} far) | %A{causes}"
