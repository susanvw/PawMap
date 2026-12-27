const { defineConfig } = require('eslint/config');
const expo = require('eslint-config-expo/flat');

module.exports = defineConfig([
  expo,
  { ignores: ['node_modules/*', '.expo/*', 'dist/*'] },
  // Loading when a screen opens sets a loading state from an effect on purpose.
  { rules: { 'react-hooks/set-state-in-effect': 'off' } },
  // Tests mock modules with require().
  { files: ['__tests__/**', 'jest.setup.tsx'], rules: { '@typescript-eslint/no-require-imports': 'off', 'react/display-name': 'off' } },
]);
