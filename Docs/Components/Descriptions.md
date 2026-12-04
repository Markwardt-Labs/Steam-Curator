# Descriptions

A game's full description is written in the store's own markup. The information screen reads it into parts, loads
the pictures among them and lays them out much as the store's page does. Cards use a plain text form instead.

## Reading

The parser follows what the store's pages make of the markup, as seen in their HTML:

- A line end in running text is a line break.
- Headings, lists, tables, quotes and code take lines of their own, so line ends just before them add nothing. After
  them, and around pictures, the first line end only finishes the line, and each further one leaves a line empty.
- A paragraph has space around it whatever the line ends.
- Pictures with nothing between them share a line while they fit.

Descriptions are written by many hands, so nothing is an error: tags the parser does not know stay as text, a tag
closed out of order closes what is inside it, and one never closed lasts to the end. `\[` is a literal bracket.

Users' reviews and developers' answers to them are read and shown the same way, except that only links to Steam's own
sites can be followed, other links staying as their text.

Pictures and animations are only taken from Steam's own servers over HTTPS. Anything else could report who reads a
description, or have the video player open a file.

## Showing

The column is as wide as that of a store page, which pictures are made for: wider ones are narrowed to it. Sizes,
colors and spacing follow the store's style sheets, with the app's own font. Space between two parts is the larger
of what each asks for, as in a web page.

A picture whose size the description gives holds its place before it arrives, so that text does not move. One that
cannot be had is left out.

## Animations

An animation plays only while some of it is on screen, since a description can hold dozens, and each playing one
decodes a video. Leaving the screen frees its player, so it starts over on return. Until it plays, and if it cannot,
its poster picture is shown. Nothing is said about a missing GStreamer, which the viewer above already does.
