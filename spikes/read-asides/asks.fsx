// Which questions code answers from the sheets, and how: the labelled questions of the ask sets and lines of our own. No model.
//   dotnet build tests/RPGGen.Core.Tests, then: dotnet fsi spikes/read-asides/asks.fsx
#I "../../tests/RPGGen.Core.Tests/bin/Debug/net11.0"
#r "FsToolkit.ErrorHandling.dll"
#r "Expecto.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Core.Tests.dll"
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let ours =
    [ "How hurt are we?"; "What's my health?"; "How many hit points does Bram have?"; "How many hit points has the wolf?"
      "What condition is our boat in?"; "What is the condition of my sword?"; "Is our food poisoned?"; "Is my drink poisoned?"; "Can we get the guard poisoned?"
      "Am I poisoned?"; "Is Bram poisoned?"; "Are any of us frightened?"; "Would we be exhausted if we walked all night?"; "Is the guard frightened of us?"
      "Are we invisible to them?"; "Can Mira be charmed by the song?"; "Is the prisoner restrained by our rope?"; "What are my conditions?"
      "Is there a slot in the wall for our coin?"; "How many spell slots do I have?"; "What spells do we have?"; "Do the runes on our door look like spells?"
      "What does Shield do?"; "What does the shield do?"; "What does light do to our eyes?"; "What is bless?"; "Tell me about sleep"; "What does friends do for us?"
      "Does our health matter to him?"; "Is a health potion among our things?"; "Do we have a potion that restores hit points?"; "How many hit points does a healing potion give us?"
      "Do we get our hit points back if we rest?"; "When do we get our spells back?"; "How do we get rid of poisoned?"; "What does being frightened do to me?"
      "How much gold do we have?"; "What level am I?"; "What is my armour class?"; "What can I do?"; "What time is it?"; "Can we take a long rest?"
      "How do I use Second Wind?"; "What does second wind do?"; "Has Bram used his second wind?"; "Will the health of the old man fail before we reach him?"
      "Should we cast light in here?"; "Could I cast sleep on the guard?"; "Is the guard casting a spell on us?"; "Who here can cast?" ]

for question in ours do
    printfn "%-68s %s" question (Ask.answer world (Commands.defaultActor world) question |> Option.defaultValue "-> the DM")
