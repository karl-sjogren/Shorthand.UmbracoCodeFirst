import { themes as prismThemes } from 'prism-react-renderer';
import type { Config } from '@docusaurus/types';
import type * as Preset from '@docusaurus/preset-classic';
import codeSnippets from './src/remark/code-snippets';

// This runs in Node.js - Don't use client-side code here (browser APIs, JSX...)

const repositoryUrl = 'https://github.com/karl-sjogren/Shorthand.UmbracoCodeFirst';

const config: Config = {
  title: 'Umbraco Code First',
  tagline: 'Declare Umbraco Data Types, Document Types and more as C# classes.',
  favicon: 'img/logo.svg',

  future: {
    v4: true,
  },

  url: 'https://karl-sjogren.github.io',
  baseUrl: '/Shorthand.UmbracoCodeFirst/',
  trailingSlash: false,

  organizationName: 'karl-sjogren',
  projectName: 'Shorthand.UmbracoCodeFirst',

  onBrokenLinks: 'throw',
  onBrokenAnchors: 'throw',
  markdown: {
    mermaid: true,
    hooks: {
      onBrokenMarkdownLinks: 'throw',
    },
  },

  i18n: {
    defaultLocale: 'en',
    locales: ['en'],
  },

  presets: [
    [
      'classic',
      {
        docs: {
          sidebarPath: './sidebars.ts',
          editUrl: `${repositoryUrl}/tree/develop/gh-pages/`,
          beforeDefaultRemarkPlugins: [codeSnippets],
        },
        blog: false,
        theme: {
          customCss: './src/css/custom.css',
        },
      } satisfies Preset.Options,
    ],
  ],

  plugins: [
    [
      './src/plugins/landing-example.ts',
      {
        snippet: 'Site/Models/DataTypes/HeadingDataType.cs#heading-data-type',
        title: 'HeadingDataType.cs',
      },
    ],
  ],

  themes: [
    '@docusaurus/theme-mermaid',
    [
      '@easyops-cn/docusaurus-search-local',
      {
        hashed: true,
        indexBlog: false,
        docsRouteBasePath: '/docs',
        highlightSearchTermsOnTargetPage: true,
        explicitSearchResultPath: true,
      },
    ],
  ],

  themeConfig: {
    image: 'img/social-card.png',
    announcementBar: {
      id: 'experimental',
      content:
        '<span class="ucf-announcement__label">Experimental</span> Shorthand.UmbracoCodeFirst is an experiment, not a production-ready library. It may change a lot or stop being developed. <a href="https://github.com/karl-sjogren/Shorthand.UmbracoCodeFirst#readme">Read more</a>',
      // The theme applies these as inline styles, so they point at variables that
      // src/css/custom.css defines per colour mode.
      backgroundColor: 'var(--ucf-announcement-background)',
      textColor: 'var(--ucf-announcement-text)',
      isCloseable: false,
    },
    colorMode: {
      respectPrefersColorScheme: true,
    },
    navbar: {
      style: 'dark',
      title: 'Umbraco Code First',
      logo: {
        alt: 'Umbraco Code First logo',
        src: 'img/logo.svg',
      },
      items: [
        { type: 'docSidebar', sidebarId: 'gettingStarted', position: 'left', label: 'Getting started' },
        { type: 'docSidebar', sidebarId: 'howItWorks', position: 'left', label: 'How it works' },
        { type: 'docSidebar', sidebarId: 'api', position: 'left', label: 'API' },
        { type: 'docSidebar', sidebarId: 'analyzers', position: 'left', label: 'Analyzers' },
        {
          type: 'html',
          position: 'right',
          value: '<span class="navbar-version-badge" title="The package major version matches the Umbraco major version">Umbraco 19</span>',
        },
        { type: 'search', position: 'right' },
        { href: 'https://www.nuget.org/packages/Shorthand.UmbracoCodeFirst', label: 'NuGet', position: 'right' },
        { href: repositoryUrl, label: 'GitHub', position: 'right' },
      ],
    },
    footer: {
      style: 'dark',
      links: [
        {
          title: 'Documentation',
          items: [
            { label: 'Getting started', to: '/docs/getting-started' },
            { label: 'How it works', to: '/docs/how-it-works' },
            { label: 'API', to: '/docs/api' },
            { label: 'Analyzers', to: '/docs/analyzers' },
          ],
        },
        {
          title: 'More',
          items: [
            { label: 'GitHub', href: repositoryUrl },
            { label: 'NuGet', href: 'https://www.nuget.org/packages/Shorthand.UmbracoCodeFirst' },
            { label: 'Issues', href: `${repositoryUrl}/issues` },
          ],
        },
      ],
      copyright: `Copyright © ${new Date().getFullYear()} Karl-Johan Sjögren. Built with Docusaurus.`,
    },
    mermaid: {
      options: {
        flowchart: {
          // Wider labels so the description lines in diagram nodes do not wrap after every word or two.
          wrappingWidth: 320,
          // Room between a subgraph's border and its title, and between the title and the nodes.
          subGraphTitleMargin: { top: 12, bottom: 8 },
        },
      },
    },
    prism: {
      theme: prismThemes.github,
      darkTheme: prismThemes.dracula,
      additionalLanguages: ['csharp', 'powershell', 'json', 'bash', 'cshtml'],
    },
  } satisfies Preset.ThemeConfig,
};

export default config;
