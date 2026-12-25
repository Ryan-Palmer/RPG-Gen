/// The regions a story can open (#514, docs/design/regions.md): ours, and those of the player's own files.
module RPGGen.Core.Atlas

open RPGGen.Core.Tables.Rows

let private words (text: string) = text.Split([| ' '; '\n' |], System.StringSplitOptions.RemoveEmptyEntries).Length

/// Every reason a region cannot be used. The same for our rows and for a file.
let faults (region: RegionRow) : string list =
    let texts =
        [ "its land", region.Land
          "its tone", region.Tone
          for place in region.Places do
              $"what to see at {place.Name}", place.See
              $"what to ask at {place.Name}", place.Ask
          for way in region.Ways do
              "a way", way.Text

              for shut in Option.toList way.Shut do
                  "how a way is shut", shut
          for shut in Option.toList region.BelowShut do
              "how the part below is shut", shut
          for danger in region.Dangers do
              "a danger", danger.Text ]

    let ids = region.Places |> List.map (_.Name >> Slug.ofName)
    let below = region.Places |> List.filter (fun place -> place.Part = Part.Below)

    [ if region.Id = "" || Slug.ofName region.Id <> region.Id then
          "its Id is small letters, digits and hyphens"
      if Slug.ofName region.Name = "" then
          "it has no name"
      if region.Settings.IsEmpty then
          "it has no settings"
      if region.Places.Length < 8 || region.Places.Length > 14 then
          $"it has {region.Places.Length} places, not 8 to 14"
      if List.contains "" ids || (List.distinct ids).Length < ids.Length then
          "two of its places share a name, or one has none"
      if below.Length < 2 || below.Length = region.Places.Length then
          "it needs at least 2 places below, and one that is not"
      if not (region.Places |> List.exists _.Hub) then
          "no place where people come and go"
      // The big event waits at one of them (#469).
      if (region.Places |> List.filter (_.Safe >> not)).Length < 3 then
          "it needs at least 3 places that are not safe"
      if region.Ways.Length < 2 || region.Ways.Length > 4 then
          $"it has {region.Ways.Length} ways in and out, not 2 to 4"
      if region.Dangers.Length < 3 || region.Dangers.Length > 4 then
          $"it has {region.Dangers.Length} dangers, not 3 or 4"
      for name, text in texts do
          if text.Trim() = "" then
              $"{name} is empty"
          elif words text > 40 then
              $"{name} is longer than 40 words"
      for danger in region.Dangers do
          if danger.Level < 1 || danger.Level > 20 then
              $"a danger from level {danger.Level}"

          match danger.Foe with
          | Some key when (Srd.tryStatBlock key).IsNone -> $"no stat block is called {key}"
          | _ -> () ]
