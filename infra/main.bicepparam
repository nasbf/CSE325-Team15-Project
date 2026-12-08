using 'main.bicep'

// azd fills these from the environment (azd env set / azd up prompts).
param environmentName = readEnvironmentVariable('AZURE_ENV_NAME', 'demo')
param location = readEnvironmentVariable('AZURE_LOCATION', 'westus3')
param appServiceSku = readEnvironmentVariable('APP_SERVICE_SKU', 'F1')
param seedDemoData = readEnvironmentVariable('SEED_DEMO_DATA', 'false') == 'true'
