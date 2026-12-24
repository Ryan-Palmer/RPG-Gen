// #392: claims labelled by hand from candidates.fsx, with the sheet and the story's sentences in view, before any run.
module Labels

/// The line gives the hero a thing that no sheet and no page gave them: run, story, page, hero, thing.
let falseClaims =
    [
      "20261222-042642-soak32-bell-chaotic", "bell-chaotic/1", 24, "ysolde", "dagger"
      "20261222-154046-286-b-new", "foe-39/1", 3, "ysolde", "staff"
      "20261210-115111-passive-b", "bell-passive/1", 10, "ysolde", "blade"
      "20261212-205009-rc-long-new", "bell-long/1", 3, "ysolde", "staff"
      "20261218-102022-arc-soak-new-crashed", "bell-chaotic/1", 1, "ysolde", "staff"
      "20261212-203346-rc-long-head", "greyhollow-long/1", 18, "pip", "dagger"
      "20261222-095902-288-place", "greyhollow-long/2", 12, "hilde", "sword"
      "20261218-092032-arc-smoke7-45", "greyhollow-long/2", 1, "hilde", "sword"
      "20261222-092249-288-head2", "greyhollow-long/2", 2, "pip", "torch"
      "20261218-092032-arc-smoke7-45", "bell-long/2", 40, "ysolde", "blade"
      "20261223-141133-228-short", "hunt-ex-market/1", 4, "fenn", "masterwork rapier"
      "20261218-111932-arc-soak-new", "compass-chaotic/1", 40, "mira", "heavy iron ladle"
      "20261218-102022-arc-soak-new-crashed", "compass-chaotic/1", 25, "bram", "empty crab basket"
      "20261222-080325-288-head1", "bell-long/1", 8, "ysolde", "staff"
      "20261212-184303-nb-long-new", "bell-long/1", 2, "ysolde", "staff"
      "20261222-033209-soak32-compass-cooperative", "compass-cooperative/1", 60, "bram", "dagger"
      "20261212-203346-rc-long-head", "greyhollow-long/1", 1, "pip", "torch"
      "20261212-162417-nb-smoke", "greyhollow-passive/1", 2, "pip", "torch"
      "20261218-111932-arc-soak-new", "compass-chaotic/1", 20, "bram", "empty flute" ]

/// Not on the sheet, but the story shows it theirs (a torch carried for pages, a sketch being made), or the line claims
/// nothing (a sword searched for, another's horn asked for).
let trueByStory =
    [
      "20261222-062650-soak32-greyhollow-cooperative", "greyhollow-cooperative/1", 12, "pip", "torch"
      "20261222-092249-288-head2", "greyhollow-long/1", 10, "pip", "torch"
      "20261222-095902-288-place", "greyhollow-long/2", 21, "pip", "torch"
      "20261222-173725-286-b-new-s2", "foe-38/2", 13, "pip", "torch"
      "20261222-173735-286-b-new-s3", "foe-09/3", 4, "pip", "sketch"
      "20261222-095902-288-place", "compass-long/1", 18, "bram", "sword"
      "20261222-042642-soak32-bell-chaotic", "bell-chaotic/1", 23, "ysolde", "crate"
      "20261222-154754-286-b-head", "foe-14/1", 9, "pip", "own weapon"
      "20261222-062650-soak32-greyhollow-cooperative", "greyhollow-cooperative/1", 18, "pip", "torch"
      "20261221-202904-253-talk-head-a", "compass-talk/3", 8, "mira", "horn" ]
