import { createBrowserRouter, Navigate } from 'react-router-dom'
import { Layout } from '../components/Layout'
import { RequireAuth } from '../features/auth/RequireAuth'
import { AccountPage } from '../pages/AccountPage'
import { AdminBikesPage } from '../pages/AdminBikesPage'
import { AdminHiddenDocumentsPage } from '../pages/AdminHiddenDocumentsPage'
import { AdminLoginPage } from '../pages/AdminLoginPage'
import { AdminPage } from '../pages/AdminPage'
import { AdminPaymentsPage } from '../pages/AdminPaymentsPage'
import { BikeDetailPage } from '../pages/BikeDetailPage'
import { HomePage } from '../pages/HomePage'
import { LoginPage } from '../pages/LoginPage'
import { OfferPage } from '../pages/OfferPage'
import { PrivacyPage } from '../pages/PrivacyPage'

export const router = createBrowserRouter([
  {
    path: '/',
    element: <Layout />,
    children: [
      { index: true, element: <HomePage /> },
      { path: 'bikes/:id', element: <BikeDetailPage /> },
      { path: 'offer', element: <OfferPage /> },
      { path: 'privacy', element: <PrivacyPage /> },
      { path: 'login', element: <LoginPage /> },
      { path: 'admin/login', element: <AdminLoginPage /> },
      {
        path: 'account',
        element: (
          <RequireAuth role="customer">
            <AccountPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin/bikes',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminBikesPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin/payments',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminPaymentsPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin/documents/hidden',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminHiddenDocumentsPage />
          </RequireAuth>
        ),
      },
      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
])
