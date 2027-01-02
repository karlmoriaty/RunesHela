#!/usr/bin/env node
'use strict';

const pkg = require('./package.json');

const args = process.argv.slice(2);
const command = args[0];

if (command === '--version' || command === '-v' || command === 'version') {
  console.log(pkg.version);
  process.exit(0);
}

const help = `RunesHela ${pkg.version}

Compile-time CLI framework for .NET: one declaration generates parsing,
binding, help, completion, man pages, JSON Schema, and MCP tools.

This npm package is the official npm entry point and quickstart helper.
The framework itself is distributed via NuGet:

  dotnet add package RunesHela

Usage:
  npx runeshela            Show quickstart and links
  npx runeshela --version  Print the package version
  npx runeshela --help     Show this help

Links:
  Repository  https://github.com/karlmoriaty/RunesHela
  Docs        https://karlmoriaty.github.io/RunesHela/
  NuGet       https://www.nuget.org/packages/RunesHela
  Changelog   https://github.com/karlmoriaty/RunesHela/blob/main/CHANGELOG.md
`;

if (command === '--help' || command === '-h' || command === 'help') {
  console.log(help);
  process.exit(0);
}

if (command) {
  console.error(`Unknown command: ${command}\n`);
  console.error(help);
  process.exit(1);
}

console.log(help);
