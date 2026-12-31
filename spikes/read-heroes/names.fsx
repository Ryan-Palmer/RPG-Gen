// Names that a party, a place and people of the library may have: which are taken, and what is said of the others (no model).
#load "../refs.fsx"
open RPGGen.Core
open RPGGen.Engine
let hero name cls : Creation.PcChoice =
    let data = (Srd.tryClass cls).Value
    { Name = name; Pronouns = Some Pronouns.They; Concept = "c"; Looks = "l"; Class = cls; Array = (Creation.suggested cls).Value; Plus2 = Strength; Plus1 = Constitution
      Skills = List.truncate data.SkillCount data.SkillChoices; Expertise = List.truncate (Creation.expertiseCount cls) data.SkillChoices }
let world place party : Creation.WorldChoice =
    { Title = "The Ford"; Genre = "g"; Tone = ""; Magic = ""; Limits = ""; ArtStyle = "a"; Place = place; PlaceDescription = "d"; PlaceLooks = "l"; Weather = ""; StartHour = 9; Party = party }
let show what (result: Result<_, string list>) = printfn "%-34s %s" what (match result with Ok _ -> "TAKEN" | Error reasons -> String.concat " ; " reasons)
let ids result = match result with Ok spec -> (match Setup.opening spec with Ok events -> printfn "   ids %A" (Evolve.fold Evolve.empty events).Party | _ -> ()) | _ -> ()
let run what place names = let result = Creation.opening (world place (names |> List.map (fun name -> hero name "fighter"))) in show what result; ids result
run "hero is the place" "Mill Ford" [ "Mill Ford" ]
run "hero is the place, the" "The Raven" [ "Raven" ]
run "Zoe twice accents" "X" [ "Zoë"; "Zoé" ]
run "copy" "X" [ "Tamsin Reed"; "Tamsin Reed (copy)" ]
run "Soren" "X" [ "Søren"; "Ægir" ]
run "one is the other's last" "X" [ "Reed"; "Tamsin Reed" ]
run "same last" "X" [ "Tamsin Reed"; "Odo Reed" ]
run "words" "X" [ "You"; "Everyone" ]
run "party" "X" [ "The Party"; "Nobody" ]
run "titles" "X" [ "Ser Bram"; "Ser Odo" ]
run "tab" "X" [ "Mira\tVale"; "Mira Stone" ]
run "bidi/ctl" "X" [ "Mi\u0000ra" ]
run "quote" "X" [ "Mira \"Quick\" Vale" ]
run "digits" "X" [ "7" ]
run "curly" "X" [ "D’Arn"; "D'Arn" ]
let lib name cls : CharacterLibrary.LibraryCharacter = { Hero = hero name cls; Talk = None; Portrait = None }
let ask what party picked = show what (CharacterLibrary.people party [ "The Ford" ] (picked |> List.map (fun name -> lib name "fighter")))
ask "person short of hero" [ "Tamsin Reed" ] [ "Tamsin" ]
ask "person same first as hero" [ "Tamsin Reed" ] [ "Tamsin Vole" ]
ask "two people same first" [ ] [ "Tamsin Vole"; "Tamsin Reed" ]
ask "same as hero" [ "Tamsin Reed" ] [ "tamsin reed" ]
ask "a person whose name is the place" [] [ "Ford" ]
