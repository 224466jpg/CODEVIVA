import { Routes } from '@angular/router';
import { HistoryComponent } from './pages/history/history.component';
import { SubmitComponent } from './pages/submit/submit.component';
import { VivaComponent } from './pages/viva/viva.component';

export const routes: Routes = [
  { path: '', redirectTo: 'submit', pathMatch: 'full' },
  { path: 'submit', component: SubmitComponent },
  { path: 'viva/:id', component: VivaComponent },
  { path: 'history', component: HistoryComponent },
  { path: '**', redirectTo: 'submit' }
];
