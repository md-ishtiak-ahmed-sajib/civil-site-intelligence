targetScope = 'subscription'

@description('Resource group containing the Civil Site Intelligence environment.')
param resourceGroupName string
@description('Environment name used in the budget record.')
param environmentName string = 'beta'
@description('Publisher-approved monthly budget in U.S. dollars.')
@minValue(1)
param monthlyBudgetUsd int = 100
@description('Monitored email that receives budget notifications.')
param alertEmail string = 'ishtiaksajib.duengg@bec.edu.bd'
@description('First day of the current billing month in ISO 8601 format.')
param budgetStartDate string = utcNow('yyyy-MM-01')

resource budget 'Microsoft.Consumption/budgets@2023-11-01' = {
  name: 'civil-site-intelligence-${environmentName}'
  properties: {
    amount: monthlyBudgetUsd
    category: 'Cost'
    timeGrain: 'Monthly'
    timePeriod: { startDate: budgetStartDate }
    filter: {
      dimensions: { name: 'ResourceGroupName', operator: 'In', values: [resourceGroupName] }
    }
    notifications: {
      actual50: { enabled: true, operator: 'GreaterThanOrEqualTo', threshold: 50, thresholdType: 'Actual', contactEmails: [alertEmail] }
      actual80: { enabled: true, operator: 'GreaterThanOrEqualTo', threshold: 80, thresholdType: 'Actual', contactEmails: [alertEmail] }
      actual100: { enabled: true, operator: 'GreaterThanOrEqualTo', threshold: 100, thresholdType: 'Actual', contactEmails: [alertEmail] }
    }
  }
}

output budgetName string = budget.name
