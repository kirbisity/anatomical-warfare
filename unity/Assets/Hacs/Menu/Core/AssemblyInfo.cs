using System.Runtime.CompilerServices;

// The tests read the golden files with the menu's own JSON reader (Json is internal).
[assembly: InternalsVisibleTo("Hacs.Menu.Tests")]
