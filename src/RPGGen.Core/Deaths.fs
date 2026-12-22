/// The deaths of party members, told by code (#290, docs/design/untold-deaths.md): a page's last dice fall after its beat and
/// summary are written, so what the model wrote may still have a member who died on the page alive.
module RPGGen.Core.Deaths

/// The party members who died between the world `before` a page and the world `after` it, in party order.
let between (before: World) (after: World) : Character list =
    let dead (world: World) id = world.Characters.TryFind id |> Option.filter (fun character -> character.Life = Dead)

    after.Party |> List.choose (fun id -> if (dead before id).IsSome then None else dead after id)

/// `text` with one plain sentence after it for each of `died`; `text` itself when nobody died.
let toldAfter (died: Character list) (text: string) =
    let sentences = died |> List.map (fun character -> $"{character.Name} is dead.")

    String.concat " " ((if text = "" then [] else [ text ]) @ sentences)

/// The party members dead at the end of `pages`, in party order, each with the page they died on.
let ofPages (pages: Page list) : (Character * int) list =
    let world = Evolve.ofPages pages

    [ for character in world.Party |> List.choose world.Characters.TryFind do
          if character.Life = Dead then
              match
                  pages
                  |> List.tryFindBack (fun page -> page.Events |> List.contains (LifeChanged(character.Id, Dead)))
              with
              | Some page -> character, page.Number
              | None -> () ]
