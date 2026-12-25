/// The aim the heroes believe (#469, docs/design/aim.md): when it is asked for, and which lines are kept.
module RPGGen.Core.HeroAim

/// The longest line that is kept.
let private maxLength = 200

/// Has something happened on the page that may change what the heroes mean to do: a quest started or ended, an act
/// ended, or a secret earned on it.
let changed (events: Event list) (notebook: DmNotebook) (page: int) =
    events
    |> List.exists (fun event ->
        match event with
        | QuestStarted _
        | QuestEnded _
        | ActEnded _ -> true
        | _ -> false)
    || notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some page)

/// The writer's line as it is kept, or why it is not: it is the heroes' own words, short, and names nothing that the
/// players have not seen.
let accept (seen: PlayersView.Seen) (line: string) : Result<string, string> =
    let line = line.Trim()

    if not (line.StartsWith "We ") then
        Error "the line does not begin with \"We\""
    elif line.Length > maxLength then
        Error $"the line is over {maxLength} characters"
    elif line.Contains '[' then
        Error "the line holds an id"
    elif PlayersView.namesHidden seen line then
        Error "the line names something the players have not seen"
    else
        Ok line
