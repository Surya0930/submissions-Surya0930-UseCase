import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { environment } from '../environments/environment';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css'
})
export class AppComponent {
  flightNumber = 'BA123';
  date = '2026-07-14';
  result: any = null;
  errorMessage = '';
  isLoading = false;

  async search(): Promise<void> {
    this.isLoading = true;
    this.errorMessage = '';
    this.result = null;

    try {
      const response = await fetch(`${environment.apiBaseUrl}/flights/status?flightNumber=${encodeURIComponent(this.flightNumber)}&date=${encodeURIComponent(this.date)}`);
      const payload = await response.json();

      if (!response.ok) {
        this.errorMessage = payload.message || 'The API returned an error.';
        return;
      }

      this.result = payload;
    } catch (error) {
      this.errorMessage = 'Unable to reach the flight status API.';
    } finally {
      this.isLoading = false;
    }
  }

  getStatusClass(status: string): string {
    return {
      OnTime: 'status-on-time',
      Delayed: 'status-delayed',
      Cancelled: 'status-cancelled',
      Diverted: 'status-diverted',
      Unknown: 'status-unknown'
    }[status] ?? 'status-unknown';
  }
}
