import { useRef } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Button, ProgressBar } from '@fluentui/react-components'
import { ArrowDownload24Regular, Checkmark20Regular, CreditCardPerson24Regular, Delete24Regular, Image24Regular, ShieldLock24Regular, SignOut24Regular } from '@fluentui/react-icons'
import { api } from '../api'
import { getCurrentAccount, isAuthenticationConfigured, signOut } from '../auth'
import { offlineReports } from '../offline'
import { OperationNotice } from '../components/OperationNotice'

type CommerceMode = 'disabled' | 'beta_grants' | 'stripe'

function configuredCommerceMode(): CommerceMode {
  const value = import.meta.env.VITE_BILLING_MODE as string | undefined
  return value === 'beta_grants' || value === 'stripe' ? value : import.meta.env.DEV ? 'beta_grants' : 'disabled'
}

export function AccountPage() {
  const queryClient = useQueryClient()
  const logoInput = useRef<HTMLInputElement>(null)
  const usage = useQuery({ queryKey: ['usage'], queryFn: api.getUsage })
  const branding = useQuery({ queryKey: ['branding'], queryFn: api.getBranding })
  const logo = useQuery({ queryKey: ['branding-logo', branding.dataUpdatedAt], queryFn: api.getLogoDataUrl, enabled: branding.data?.hasLogo === true })
  const checkout = useMutation({ mutationFn: api.createCheckout, onSuccess: data => { window.location.href = data.url } })
  const portal = useMutation({ mutationFn: api.createPortal, onSuccess: data => { window.location.href = data.url } })
  const deleteAccount = useMutation({ mutationFn: api.deleteAccount, onSuccess: async () => { await offlineReports.clear(); window.location.assign('/') } })
  const uploadLogo = useMutation({ mutationFn: api.uploadLogo, onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: ['branding'] }); await queryClient.invalidateQueries({ queryKey: ['branding-logo'] }) } })
  const deleteLogo = useMutation({ mutationFn: api.deleteLogo, onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: ['branding'] }); queryClient.removeQueries({ queryKey: ['branding-logo'] }) } })
  const exportAccount = useMutation({ mutationFn: api.exportAccount })
  const data = usage.data
  const account = getCurrentAccount()
  const privacyUrl = (import.meta.env.VITE_PRIVACY_URL as string | undefined) ?? '/privacy'
  const termsUrl = (import.meta.env.VITE_TERMS_URL as string | undefined) ?? '/terms'
  const supportUrl = (import.meta.env.VITE_SUPPORT_URL as string | undefined) ?? '/support'
  const displayName = account?.name ?? 'Demo Consultant'
  const initials = displayName.split(/\s+/).map(value => value[0]).join('').slice(0, 2).toUpperCase()
  const commerceMode = (data?.commerceMode as CommerceMode | undefined) ?? configuredCommerceMode()
  const developmentAccess = data?.entitlementSource === 'development' && data.plan === 'pro'
  const betaAccess = data?.entitlementSource === 'beta_grant' && data.plan === 'pro'
  const betaDeveloperAccess = data?.entitlementSource === 'beta_developer' && data.plan === 'pro'
  const reportsUnlimited = data?.reportsUnlimited === true
  const projectsUnlimited = data?.projectsUnlimited === true
  const accessEndsAt = data?.accessEndsAt ? new Date(data.accessEndsAt).toLocaleString() : null
  const planTitle = developmentAccess ? 'Local Pro test' : betaDeveloperAccess ? 'Developer Beta Pro' : betaAccess ? 'Beta Pro access' : data?.plan === 'pro' ? 'Pro' : 'Free'
  const deleteBillingText = commerceMode === 'stripe' && data?.plan === 'pro'
    ? ' An active Stripe subscription is canceled immediately, and remaining paid access is forfeited.'
    : ''
  const logout = async () => { await offlineReports.clear(); await signOut() }
  const confirmDeletion = () => window.confirm(`Delete the account and permanently remove all Civil Site Intelligence data?${deleteBillingText} This cannot be undone.`)

  return <div className="page-stack narrow-page">
    <header className="page-heading"><span className="section-kicker">INDIVIDUAL WORKSPACE</span><h1>Account and plan</h1><p>Manage report allowance, access, local copies, and the data retained by this device.</p></header>
    <section className="account-grid">
      <article className="profile-card"><span className="large-avatar">{initials}</span><div><span className="section-kicker">SIGNED IN</span><h2>{displayName}</h2><p>{account?.username ?? 'Development identity · Entra activates when configured.'}</p></div>{isAuthenticationConfigured && <Button icon={<SignOut24Regular />} onClick={() => void logout()}>Sign out</Button>}</article>
      <article className="usage-card"><div><span className="section-kicker">CURRENT PLAN</span><h2>{planTitle}</h2></div>
        {developmentAccess && <p>Development-only access. It cannot enable Pro in a production release.</p>}
        {betaDeveloperAccess && <p>No payment is collected. This access is available only in the private beta and can be revoked.</p>}
        {betaAccess && <p>Time-limited beta access{accessEndsAt ? ` ends ${accessEndsAt}` : ''}. No payment was taken.</p>}
        {commerceMode === 'stripe' && data?.plan === 'pro' && data.billingStatus === 'past_due' && data.graceEndsAt && <p className="module-warning">Payment is past due. Pro remains available until {new Date(data.graceEndsAt).toLocaleString()} while payment is recovered.</p>}
        <strong>{data?.reportsUsed ?? 0} <small>{reportsUnlimited ? 'reports used · Unlimited allowance' : `of ${data?.reportLimit ?? 2} reports used`}</small></strong>{!reportsUnlimited && <ProgressBar value={data ? data.reportsUsed / data.reportLimit : 0} />}<span>{reportsUnlimited ? 'No application report quota in this private beta' : `Resets ${data ? new Date(data.periodEnd).toLocaleDateString() : '—'}`}</span>
      </article>
    </section>
    <section className="pricing-panel"><div><span className="section-kicker">PROFESSIONAL PLAN</span><h2>Civil Site Intelligence Pro</h2><p>For consultants producing client-ready evidence packages.</p></div>
      <div className="feature-list"><span><Checkmark20Regular />{reportsUnlimited ? 'Unlimited report runs in this private beta' : '25 report runs per calendar month during beta'}</span><span><Checkmark20Regular />Unwatermarked PDF reports</span><span><Checkmark20Regular />CSV and GeoJSON exports</span><span><Checkmark20Regular />Custom company branding</span><span><Checkmark20Regular />{projectsUnlimited ? 'Unlimited saved projects in this private beta' : '100 saved projects'}</span></div>
      <div className="price">
        {commerceMode === 'stripe' && <><strong>$19<small>/month</small></strong>{data?.plan === 'pro' ? <Button onClick={() => portal.mutate()} icon={<CreditCardPerson24Regular />}>Manage billing</Button> : <Button appearance="primary" onClick={() => checkout.mutate()} disabled={checkout.isPending}>Upgrade with Stripe</Button>}<small>No automatic overage charges</small></>}
        {commerceMode === 'beta_grants' && <><strong>Private beta <small>access</small></strong><Button disabled>{betaAccess || betaDeveloperAccess || developmentAccess ? 'Access enabled' : 'Invitation required'}</Button><small>No payment is collected during beta.</small></>}
        {commerceMode === 'disabled' && <><strong>Not offered<small>in this release</small></strong><Button disabled>Free release</Button><small>Paid subscriptions are disabled.</small></>}
      </div>
    </section>
    {commerceMode === 'stripe' && (checkout.error || portal.error) && <p className="form-error">Billing is temporarily unavailable. Try again later or contact support.</p>}
    <section className="settings-list">
      <article><ShieldLock24Regular /><div><strong>Privacy, terms, and support</strong><p>Provider keys remain server-side. Project locations should be treated as potentially sensitive client data.</p></div><div className="branding-actions"><Button as="a" href={privacyUrl} target="_blank" rel="noreferrer" disabled={!privacyUrl}>Privacy</Button><Button as="a" href={termsUrl} target="_blank" rel="noreferrer" disabled={!termsUrl}>Terms</Button><Button as="a" href={supportUrl} target="_blank" rel="noreferrer" disabled={!supportUrl}>Support</Button></div></article>
      {data?.plan === 'pro' && <article><Image24Regular /><div><strong>Company logo</strong><p>PNG or JPEG, up to 2 MB. The logo appears in Pro printable reports and rendered PDFs.</p>{logo.data && <img className="branding-preview" src={logo.data} alt="Current company logo" />}</div><div className="branding-actions"><input ref={logoInput} className="visually-hidden" type="file" accept="image/png,image/jpeg" onChange={event => { const file = event.target.files?.[0]; if (file) uploadLogo.mutate(file); event.target.value = '' }} /><Button disabled={uploadLogo.isPending} onClick={() => logoInput.current?.click()}>{branding.data?.hasLogo ? 'Replace logo' : 'Upload logo'}</Button>{branding.data?.hasLogo && <Button disabled={deleteLogo.isPending} onClick={() => deleteLogo.mutate()}>Remove</Button>}</div></article>}
      <article><ArrowDownload24Regular /><div><strong>Export account data</strong><p>Download projects, report snapshots, evidence, and account-plan metadata as JSON.</p></div><Button disabled={exportAccount.isPending} onClick={() => exportAccount.mutate()}>Export my data</Button></article>
      <article><Delete24Regular /><div><strong>Offline copies on this device</strong><p>Clear IndexedDB copies without deleting cloud reports.</p></div><Button onClick={() => void offlineReports.clear()}>Clear offline data</Button></article>
      <article><Delete24Regular /><div><strong>Delete account data</strong><p>Permanently removes cloud projects, report snapshots, entitlement metadata, stored exports, branding, and offline copies.{deleteBillingText}</p></div><Button disabled={deleteAccount.isPending} onClick={() => { if (confirmDeletion()) deleteAccount.mutate() }}>Delete account</Button></article>
    </section>
    {(uploadLogo.error || deleteLogo.error) && <p className="form-error">Company branding could not be updated. Confirm the file is a PNG or JPEG no larger than 2 MB.</p>}
    <OperationNotice error={usage.error ?? branding.error ?? exportAccount.error} />
    {deleteAccount.error && <p className="form-error">Account data could not be deleted. Please try again or contact support.</p>}
  </div>
}
