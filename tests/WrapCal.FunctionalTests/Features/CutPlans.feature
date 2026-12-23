@functional
Feature: Cut plans

  Concrete inputs and the plan they should produce, driven through the real page.
  Each sheet is asserted by name rather than by position, except where the scenario is
  about which sheet comes first — the packer's arrangement is its own business, but the
  largest piece is deliberately cut from the start of the roll.

  Scenario: A single cube
    Given a roll 100 cm wide with an overlap of 0
    And a box "Cube" measuring 20 by 20 by 20
    When I plan the wrap
    Then the cuts should be:
      | name | width | length |
      | Cube | 80.0  | 40.0   |
    And the cut plan should use 40.0 of roll
    And the cut plan should report 1 cut

  Scenario: A single book
    Given a roll 60 cm wide with an overlap of 0.5
    And a box "Book" measuring 22 by 15 by 4
    When I plan the wrap
    Then the cuts should be:
      | name | width | length |
      | Book | 38.5  | 26.5   |
    And the cut plan should use 26.5 of roll

  Scenario: A crate on a narrow roll
    Given a roll 50 cm wide with an overlap of 1
    And a box "Crate" measuring 30 by 20 by 10
    When I plan the wrap
    Then the cuts should be:
      | name  | width | length |
      | Crate | 41.0  | 61.0   |
    And the cut plan should use 61.0 of roll

  Scenario: A box measured in inches
    Given a roll 30 in wide with an overlap of 0.5
    And a box "Gadget" measuring 10 by 5 by 2
    When I plan the wrap
    Then the cuts should be:
      | name   | width  | length |
      | Gadget | 14 1/2 | 12 1/2 |
    And the cut plan should use 12.5 of roll

  Scenario: Two boxes side by side
    Given a roll 60 cm wide with an overlap of 0.5
    And a box "Book" measuring 22 by 15 by 4
    And a box "Mug" measuring 10 by 10 by 10
    When I plan the wrap
    Then the cuts should be:
      | name | width | length |
      | Book | 26.5  | 38.5   |
      | Mug  | 20.5  | 40.5   |
    And the cut plan should use 40.5 of roll
    And the cut plan should report 2 cuts

  Scenario: A crate and a cube
    Given a roll 80 cm wide with an overlap of 1
    And a box "Crate" measuring 30 by 20 by 10
    And a box "Cube" measuring 20 by 20 by 20
    When I plan the wrap
    Then the cuts should be:
      | name  | width | length |
      | Crate | 61.0  | 41.0   |
      | Cube  | 41.0  | 81.0   |
    And the cut plan should use 122.0 of roll
    And the cut plan should report 2 cuts

  Scenario: A frame and a shirt
    Given a roll 100 cm wide with an overlap of 0.5
    And a box "Shirt" measuring 15 by 10 by 2
    And a box "Frame" measuring 40 by 30 by 20
    When I plan the wrap
    Then the cuts should be:
      | name  | width | length |
      | Shirt | 17.5  | 24.5   |
      | Frame | 60.5  | 100.5  |
    And the cut plan should use 100.5 of roll
    And the cut plan should report 2 cuts

  Scenario: The same box entered with its sides in a different order
    Given a roll 30 cm wide with an overlap of 0.5
    And a box "A" measuring 9 by 6 by 1.5
    And a box "B" measuring 6 by 9 by 1.5
    And a box "C" measuring 10.75 by 5 by 4.25
    When I plan the wrap
    Then the cuts should be:
      | name | width | length |
      | A    | 11.0  | 15.5   |
      | B    | 15.5  | 11.0   |
      | C    | 15.6  | 19.1   |
    And the cut plan should use 30.1 of roll
    And the cut plan should report 3 cuts

  Scenario: The largest sheet starts the roll
    Given a roll 40 in wide with an overlap of 0.5
    And a box "Socks" measuring 9.5 by 4 by 2.875
    And a box "USB" measuring 6.375 by 6.375 by 1.375
    And a box "Clothes" measuring 12.25 by 12.25 by 4.25
    When I plan the wrap
    Then the first cut should be "Clothes"
    And the cut plan should use 29.9 of roll
