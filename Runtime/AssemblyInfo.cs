using System.Runtime.CompilerServices;

// Lets the kit's Edit Mode tests reach internal members (ReviewPrompter.Clock, KitStrings, KitUI).
[assembly: InternalsVisibleTo("MightyMinds.Kit.Tests")]
