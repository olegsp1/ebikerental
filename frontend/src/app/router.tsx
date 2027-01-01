import { createBrowserRouter, Navigate } from 'react-router-dom'
import { Layout } from '../components/Layout'
import { RequireAuth } from '../features/auth/RequireAuth'
import { AccountPage } from '../pages/AccountPage'
import { AdminAdminsPage } from '../pages/AdminAdminsPage'
import { AdminBikeRequestsPage } from '../pages/AdminBikeRequestsPage'
import { AdminBikesPage } from '../pages/AdminBikesPage'
import { AdminDocumentsPage } from '../pages/AdminDocumentsPage'
import { AdminHiddenDocumentsPage } from '../pages/AdminHiddenDocumentsPage'
import { AdminLoginPage } from '../pages/AdminLoginPage'
import { AdminPage } from '../pages/AdminPage'
import { AdminPassportPage } from '../pages/AdminPassportPage'
import { AdminPaymentsPage } from '../pages/AdminPaymentsPage'
import { AdminRentalDealsPage } from '../pages/AdminRentalDealsPage'
import { BikeDetailPage } from '../pages/BikeDetailPage'
import { BikeRequestInstructionPage } from '../pages/BikeRequestInstructionPage'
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
      { path: 'instruction', element: <BikeRequestInstructionPage /> },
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
        path: 'admin/bike-requests',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminBikeRequestsPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin/rentals',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminRentalDealsPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin/passport',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminPassportPage />
          </RequireAuth>
        ),
      },
      {
        path: 'admin/documents',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminDocumentsPage />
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
      {
        path: 'admin/admins',
        element: (
          <RequireAuth role="admin" loginPath="/admin/login">
            <AdminAdminsPage />
          </RequireAuth>
        ),
      },
      { path: '*', element: <Navigate to="/" replace /> },
    ],
  },
])
