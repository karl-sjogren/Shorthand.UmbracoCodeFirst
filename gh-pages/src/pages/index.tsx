import type { ReactNode } from 'react';
import Link from '@docusaurus/Link';
import useBaseUrl from '@docusaurus/useBaseUrl';
import useDocusaurusContext from '@docusaurus/useDocusaurusContext';
import Layout from '@theme/Layout';
import Heading from '@theme/Heading';
import CodeBlock from '@theme/CodeBlock';
import { useLandingExample } from '../components/landingExample';

import styles from './index.module.css';

type Feature = {
  title: string;
  description: ReactNode;
  to: string;
};

const features: Feature[] = [
  {
    title: 'Types as code',
    description: 'Data Types, Document Types, Element Types, Media Types, Member Types, Templates, Languages and Webhooks are partial C# classes with attributes, reviewed and versioned like the rest of your code.',
    to: '/docs/getting-started',
  },
  {
    title: 'Typed published models',
    description: 'The source generator turns each Document and Element Type into a strongly typed published model, and every declaration into alias constants, at compile time. No Models Builder.',
    to: '/docs/how-it-works/source-generator',
  },
  {
    title: 'Safe synchronization',
    description: 'At startup the definitions are created or updated in Umbraco. Synchronization never deletes; obsolete items are removed only through an explicit cleanup with a preview.',
    to: '/docs/how-it-works/synchronization',
  },
  {
    title: 'Analyzers and code fixes',
    description: 'Invalid aliases, incompatible editors, broken compositions and more are reported at compile time as errors or warnings, each with a documentation page and, often, a code fix.',
    to: '/docs/analyzers',
  },
  {
    title: 'Backoffice overview',
    description: 'Settings › Advanced › Code First shows what was synchronized, what failed and why, and, in development, the generated source behind every definition.',
    to: '/docs/how-it-works/backoffice',
  },
  {
    title: 'Per-environment settings',
    description: 'Webhook URLs and headers, startup synchronization and cluster coordination come from appsettings, so the same code runs in every environment.',
    to: '/docs/api/configuration',
  },
];

const sections = [
  { title: 'Getting started', text: 'Build an example site step by step and meet every feature.', to: '/docs/getting-started' },
  { title: 'How it works', text: 'The generator, synchronization, ownership and the backoffice.', to: '/docs/how-it-works' },
  { title: 'API reference', text: 'Every attribute, setting, MSBuild property and public type.', to: '/docs/api' },
  { title: 'Analyzers', text: 'One page per diagnostic, with causes, fixes and examples.', to: '/docs/analyzers' },
];

function Hero(): ReactNode {
  const { siteConfig } = useDocusaurusContext();
  return (
    <header className={styles.hero}>
      <div className="container">
        <img className={styles.heroLogo} src={useBaseUrl('/img/logo.svg')} alt="" width={240} height={122} />
        <Heading as="h1" className={styles.heroTitle}>
          <span className="ucf-gradient-text">Umbraco Code First</span>
        </Heading>
        <p className={styles.heroTagline}>{siteConfig.tagline}</p>
        <div className={styles.heroButtons}>
          <Link className="button button--primary button--lg" to="/docs/getting-started">
            Get started
          </Link>
          <Link className={`button button--lg ${styles.heroSecondary}`} to="/docs/api">
            API reference
          </Link>
        </div>
        <code className={styles.install}>dotnet add package Shorthand.UmbracoCodeFirst --prerelease</code>
      </div>
    </header>
  );
}

function Example(): ReactNode {
  const landingExample = useLandingExample();
  return (
    <section className={styles.example}>
      <div className="container">
        <Heading as="h2" className={styles.sectionTitle}>
          From a C# class to the backoffice
        </Heading>
        <p className={styles.sectionLead}>
          Declare the type once. The source generator gives you typed aliases and models at compile time, and
          startup synchronization creates or updates the Data Type in Umbraco.
        </p>
        <div className={styles.exampleGrid}>
          <div className={styles.exampleCode}>
            <CodeBlock language="csharp" title={landingExample.title}>
              {landingExample.code}
            </CodeBlock>
          </div>
          <figure className={styles.exampleShot}>
            <img src={useBaseUrl(landingExample.screenshot)} alt={landingExample.screenshotAlt} loading="lazy" />
            <figcaption>{landingExample.caption}</figcaption>
          </figure>
        </div>
      </div>
    </section>
  );
}

function Features(): ReactNode {
  return (
    <section className={styles.features}>
      <div className="container">
        <div className={styles.featureGrid}>
          {features.map((feature) => (
            <Link key={feature.title} className={styles.feature} to={feature.to}>
              <Heading as="h3">{feature.title}</Heading>
              <p>{feature.description}</p>
            </Link>
          ))}
        </div>
      </div>
    </section>
  );
}

function Sections(): ReactNode {
  return (
    <section className={styles.sections}>
      <div className="container">
        <Heading as="h2" className={styles.sectionTitle}>
          Documentation
        </Heading>
        <div className={styles.sectionGrid}>
          {sections.map((section) => (
            <Link key={section.title} className={styles.sectionCard} to={section.to}>
              <strong>{section.title} →</strong>
              <span>{section.text}</span>
            </Link>
          ))}
        </div>
      </div>
    </section>
  );
}

export default function Home(): ReactNode {
  const { siteConfig } = useDocusaurusContext();
  return (
    <Layout title="Code-first Umbraco definitions in C#" description={siteConfig.tagline}>
      <Hero />
      <main>
        <Example />
        <Features />
        <Sections />
      </main>
    </Layout>
  );
}
