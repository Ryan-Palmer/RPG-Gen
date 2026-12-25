// A written world (the fresh author's worlds.json of #469) as an opening: copied from spikes/act-journey/openings.fsx on claude/act-journey-469.
open System
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

/// A written world as an opening: each hero takes the sample hero of their class for numbers and gear.
let written (world: JsonElement) =
    let said (name: string) = world.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""

    let templates =
        [ Samples.compass; Samples.drownedBell; Samples.greyhollow ] |> List.collect _.Party

    let party =
        [ for hero in world.GetProperty("Party").EnumerateArray() ->
              let told (name: string) = hero.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""
              let template = templates |> List.find (fun pc -> pc.Class = told "Class")

              { template with
                  Name = told "Name"
                  Pronouns =
                    Some(
                        match told "Pronouns" with
                        | "She" -> Pronouns.She
                        | "He" -> Pronouns.He
                        | _ -> Pronouns.They
                    )
                  Concept = told "Concept"
                  Visual = told "Concept"
                  Description = told "Concept" } ]

    said "Id",
    { Samples.compass with
        Bible =
            { Samples.compass.Bible with
                Title = said "Title"
                Genre = said "Genre"
                Tone = said "Tone"
                Magic = said "Magic"
                Limits = said "Limits" }
        StartName = said "StartName"
        StartDescription = said "StartDescription"
        StartVisual = said "StartDescription"
        Party = party
        Weather = said "Weather"
        StartMinutes = world.GetProperty("Hour").GetInt32() * 60
        Brief =
            match said "Premise", said "MainQuest" with
            | "", _
            | _, "" -> None
            | premise, quest ->
                Some
                    { Premise = premise
                      MainQuest = quest
                      People = []
                      Places = []
                      Scale = StoryScale.Full } }
