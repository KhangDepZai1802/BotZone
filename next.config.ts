import type { NextConfig } from 'next';
// BOTZONE_NEXT_DIST_DIR lets the business-flow test environment build into its own folder
// (tests/business-flows/env/start-env.ps1) without touching the regular .next output.
const config: NextConfig = { output: 'standalone', poweredByHeader: false, distDir: process.env.BOTZONE_NEXT_DIST_DIR || '.next' };
export default config;
