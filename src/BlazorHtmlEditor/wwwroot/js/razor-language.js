export const razorLanguageId = 'bhe-razor';

export const razorMonarch = {
  tokenizer: {
    root: [
      [/@\*/, 'comment.razor', '@razorComment'],
      [/@(page|model|using|inject|implements|inherits|attribute|namespace|functions|section|layout)\b/, 'keyword.directive.razor'],
      [/@\{/, 'delimiter.razor', '@razorCodeBlock'],
      [/@(if|else|foreach|for|while|switch|case|do|try|catch|finally|using|lock)\b/, 'keyword.control.razor'],
      [/@[A-Za-z_]\w*(\.\w+)*(\([^)]*\))?/, 'variable.razor'],
      [/<!--/, 'comment.html', '@htmlComment'],
      [/<\/?[a-zA-Z][\w-]*/, 'tag.html', '@htmlTag'],
      [/[^<@]+/, ''],
      [/[<@]/, ''],
    ],
    razorComment: [
      [/[^*]+/, 'comment.razor'],
      [/\*@/, 'comment.razor', '@pop'],
      [/[*]/, 'comment.razor'],
    ],
    razorCodeBlock: [
      [/@\{/, 'delimiter.razor', '@push'],
      [/\{/, 'delimiter', '@push'],
      [/\}/, 'delimiter.razor', '@pop'],
      [/@[A-Za-z_]\w*/, 'variable.razor'],
      [/"([^"\\]|\\.)*"/, 'string'],
      [/'([^'\\]|\\.)*'/, 'string'],
      [/\b(var|string|int|bool|double|decimal|float|long|object|dynamic|if|else|foreach|for|while|return|new|class|public|private|protected|static|void|async|await|in|null|true|false)\b/, 'keyword'],
      [/[()[\]]/, 'delimiter'],
      [/[;,.]/, 'delimiter'],
      [/\d+/, 'number'],
      [/[a-zA-Z_]\w*/, 'identifier'],
      [/\s+/, ''],
      [/./, ''],
    ],
    htmlTag: [
      [/\/>/, 'tag.html', '@pop'],
      [/>/, 'tag.html', '@pop'],
      [/\s+/, ''],
      [/@[A-Za-z_]\w*(\.\w+)*/, 'variable.razor'],
      [/[\w-]+/, 'attribute.name.html'],
      [/=/, 'delimiter'],
      [/"[^"]*"/, 'attribute.value.html'],
      [/'[^']*'/, 'attribute.value.html'],
      [/./, ''],
    ],
    htmlComment: [
      [/[^-]+/, 'comment.html'],
      [/-->/, 'comment.html', '@pop'],
      [/-/, 'comment.html'],
    ],
  },
};

export const razorConfiguration = {
  comments: { blockComment: ['@*', '*@'] },
  brackets: [
    ['{', '}'],
    ['[', ']'],
    ['(', ')'],
  ],
  autoClosingPairs: [],
  surroundingPairs: [],
};

export function registerRazorLanguage(monaco) {
  if (monaco.languages.getLanguages().some((l) => l.id === razorLanguageId)) {
    return;
  }
  monaco.languages.register({ id: razorLanguageId, aliases: ['Razor (BlazorHtmlEditor)'] });
  monaco.languages.setMonarchTokensProvider(razorLanguageId, razorMonarch);
  monaco.languages.setLanguageConfiguration(razorLanguageId, razorConfiguration);
}
